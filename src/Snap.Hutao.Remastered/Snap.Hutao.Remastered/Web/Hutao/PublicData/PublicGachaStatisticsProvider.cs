// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Extensions.Caching.Memory;
using Snap.Hutao.Remastered.Model.Metadata;
using Snap.Hutao.Remastered.Model.Primitive;
using Snap.Hutao.Remastered.Service.GachaLog.Factory;
using Snap.Hutao.Remastered.Service.Metadata;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction;
using Snap.Hutao.Remastered.Web.Hoyolab.Hk4e.Event.GachaInfo;
using Snap.Hutao.Remastered.Web.Hutao.GachaLog;
using System.Collections.Immutable;
using System.Globalization;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Web.Hutao.PublicData;

[Service(ServiceLifetime.Singleton)]
public sealed partial class PublicGachaStatisticsProvider
{
    private const string PaimonBannersJsUrl = "https://raw.githubusercontent.com/MadeBaruna/paimon-moe/main/src/data/banners.js";
    private const string PaimonWishUrlTemplate = "https://api.paimon.moe/wish?banner={0}";
    private static readonly string[] LelaerGachaHosts = ["https://api.lelaer.com", "https://api.yshelper.com"];

    private static readonly int[] FallbackCharacterBannerIds = [300112, 300111, 300110, 300109, 300108];
    private static readonly int[] FallbackWeaponBannerIds = [400110, 400109, 400108, 400107, 400106];
    private static readonly int[] FallbackChronicledBannerIds = [500010, 500009, 500008, 500007, 500006];
    private const int StandardBannerId = 200001;

    private readonly PublicMetadataIndex metadataIndex;
    private readonly IMetadataService metadataService;
    private readonly IHttpClientFactory httpClientFactory;
    private readonly IMemoryCache memoryCache;
    private readonly ILogger<PublicGachaStatisticsProvider> logger;
    private readonly SemaphoreSlim bannerCatalogGate = new(1, 1);
    private readonly SemaphoreSlim eventStatsGate = new(1, 1);

    [GeneratedConstructor]
    public partial PublicGachaStatisticsProvider(IServiceProvider serviceProvider);

    public async ValueTask<GachaDistribution?> GetGachaDistributionAsync(GachaDistributionType distributionType, CancellationToken token = default)
    {
        if (distributionType is GachaDistributionType.BeyondStandard or GachaDistributionType.BeyondEvent)
        {
            return null;
        }

        string cacheKey = $"PublicGachaStatisticsProvider.Distribution.{distributionType}";
        if (memoryCache.TryGetValue(cacheKey, out GachaDistribution? cached) && cached is not null)
        {
            return cached;
        }

        int maxPull = distributionType is GachaDistributionType.WeaponEvent ? 80 : 90;
        IReadOnlyList<int> candidateIds = await GetCandidateBannerIdsAsync(distributionType, token).ConfigureAwait(false);

        foreach (int bannerId in candidateIds)
        {
            PublicDataParsers.ParsedPaimonMoeWish? wish = await TryFetchPaimonWishAsync(bannerId, maxPull, token).ConfigureAwait(false);
            if (wish is not null && wish.TotalValidPulls > 0 && wish.Distribution.Count > 0)
            {
                GachaDistribution distribution = new()
                {
                    TotalValidPulls = wish.TotalValidPulls,
                    Distribution = [.. wish.Distribution.Select(static pair => new PullCount { Pull = pair.Pull, Count = pair.Count })],
                };
                memoryCache.Set(cacheKey, distribution, TimeSpan.FromMinutes(30));
                return distribution;
            }
        }

        return null;
    }

    public async ValueTask<GachaEventStatistics?> GetCurrentEventStatisticsAsync(CancellationToken token = default)
    {
        const string cacheKey = "PublicGachaStatisticsProvider.CurrentEvents.v1";
        if (memoryCache.TryGetValue(cacheKey, out GachaEventStatistics? cached) && cached is not null)
        {
            return cached;
        }

        await eventStatsGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (memoryCache.TryGetValue(cacheKey, out cached) && cached is not null)
            {
                return cached;
            }

            PublicMetadataIndex.Snapshot? index = await metadataIndex.GetSnapshotAsync(token).ConfigureAwait(false);
            if (index is null)
            {
                return null;
            }

            GachaEvent? avatarEvent1 = null;
            GachaEvent? avatarEvent2 = null;
            if (await metadataService.InitializeAsync().ConfigureAwait(false))
            {
                HutaoStatisticsFactoryMetadataContext gachaContext = await metadataService
                    .GetContextAsync<HutaoStatisticsFactoryMetadataContext>(token)
                    .ConfigureAwait(false);
                ImmutableArray<GachaEvent> sorted = gachaContext.GachaEvents.Sort(static (x, y) => x.From.CompareTo(y.From));
                DateTimeOffset now = DateTimeOffset.UtcNow;
                avatarEvent1 = sorted.LastOrDefault(g => g.From < now && g.To > now && g.Type is GachaType.ActivityAvatar)
                    ?? sorted.LastOrDefault(g => g.Type is GachaType.ActivityAvatar);
                avatarEvent2 = sorted.LastOrDefault(g => g.From < now && g.To > now && g.Type is GachaType.SpecialActivityAvatar)
                    ?? sorted.LastOrDefault(g => g.Type is GachaType.SpecialActivityAvatar);
            }

            Task<PublicDataParsers.ParsedLelaerGachaStats?> lelaerTask = TryFetchLelaerGachaStatsAsync(token).AsTask();
            Task<PublicDataParsers.ParsedPaimonMoeBannerIds> idsTask = GetPaimonBannerIdsAsync(token).AsTask();
            await Task.WhenAll(lelaerTask, idsTask).ConfigureAwait(false);

            PublicDataParsers.ParsedLelaerGachaStats? lelaer = lelaerTask.Result;
            PublicDataParsers.ParsedPaimonMoeBannerIds bannerIds = idsTask.Result;

            // Fetch top live Paimon.moe banners (2 character banners, 1 weapon, 1 chronicled) for complete 5★/4★/3★ distributions
            IReadOnlyList<int> charIds = bannerIds.CharacterBannerIds.Count > 0 ? bannerIds.CharacterBannerIds : FallbackCharacterBannerIds;
            IReadOnlyList<int> weaponIds = bannerIds.WeaponBannerIds.Count > 0 ? bannerIds.WeaponBannerIds : FallbackWeaponBannerIds;
            IReadOnlyList<int> chronicledIds = bannerIds.ChronicledBannerIds.Count > 0 ? bannerIds.ChronicledBannerIds : FallbackChronicledBannerIds;

            List<PublicDataParsers.ParsedPaimonMoeWish> liveCharWishes = [];
            foreach (int id in charIds.Take(4))
            {
                if (await TryFetchPaimonWishAsync(id, 90, token).ConfigureAwait(false) is { Items.Count: > 0 } w)
                {
                    liveCharWishes.Add(w);
                    if (liveCharWishes.Count >= 2)
                    {
                        break;
                    }
                }
            }

            PublicDataParsers.ParsedPaimonMoeWish? liveWeaponWish = null;
            foreach (int id in weaponIds.Take(3))
            {
                if (await TryFetchPaimonWishAsync(id, 80, token).ConfigureAwait(false) is { Items.Count: > 0 } w)
                {
                    liveWeaponWish = w;
                    break;
                }
            }

            PublicDataParsers.ParsedPaimonMoeWish? liveChronicledWish = null;
            foreach (int id in chronicledIds.Take(3))
            {
                if (await TryFetchPaimonWishAsync(id, 90, token).ConfigureAwait(false) is { Items.Count: > 0 } w)
                {
                    liveChronicledWish = w;
                    break;
                }
            }

            Dictionary<uint, uint> ev1Map = [];
            Dictionary<uint, uint> ev2Map = [];
            Dictionary<uint, uint> weaponMap = [];
            Dictionary<uint, uint> chronicledMap = [];

            // Assign Paimon.moe character banner wishes to AvatarEvent1 / AvatarEvent2 based on UP character match
            if (liveCharWishes.Count > 0)
            {
                bool firstMatchesEv2 = avatarEvent2 is not null && WishMatchesEvent(liveCharWishes[0], avatarEvent2, index)
                    && !(avatarEvent1 is not null && WishMatchesEvent(liveCharWishes[0], avatarEvent1, index));

                if (firstMatchesEv2)
                {
                    MergePaimonItems(liveCharWishes[0], index, ev2Map);
                    if (liveCharWishes.Count > 1)
                    {
                        MergePaimonItems(liveCharWishes[1], index, ev1Map);
                    }
                }
                else
                {
                    MergePaimonItems(liveCharWishes[0], index, ev1Map);
                    if (liveCharWishes.Count > 1)
                    {
                        MergePaimonItems(liveCharWishes[1], index, ev2Map);
                    }
                }
            }

            if (liveWeaponWish is not null)
            {
                MergePaimonItems(liveWeaponWish, index, weaponMap);
            }

            if (liveChronicledWish is not null)
            {
                MergePaimonItems(liveChronicledWish, index, chronicledMap);
            }

            // Overlay Lelaer live Chinese counts (1.1M+ pulls) so current 7.3 UP stats are always fresh and huge
            if (lelaer?.RoleBanner is { } roleBanner)
            {
                int slot = 0;
                foreach ((string name, uint count) in roleBanner.ItemCounts.OrderByDescending(static kv => kv.Value))
                {
                    if (!index.TryResolveAvatarId(name, null, null, out AvatarId avatarId))
                    {
                        continue;
                    }

                    uint id = avatarId.Value;
                    bool isEv1 = avatarEvent1 is not null && avatarEvent1.UpOrangeList.Contains(id);
                    bool isEv2 = avatarEvent2 is not null && avatarEvent2.UpOrangeList.Contains(id);

                    Dictionary<uint, uint> target = (isEv1, isEv2) switch
                    {
                        (true, false) => ev1Map,
                        (false, true) => ev2Map,
                        _ => slot == 0 ? ev1Map : ev2Map,
                    };

                    target[id] = Math.Max(target.GetValueOrDefault(id), count);
                    slot++;
                }
            }

            if (lelaer?.WeaponBanner is { } weaponBanner)
            {
                foreach ((string name, uint count) in weaponBanner.ItemCounts)
                {
                    if (index.TryResolveWeaponId(name, out WeaponId weaponId))
                    {
                        weaponMap[weaponId.Value] = Math.Max(weaponMap.GetValueOrDefault(weaponId.Value), count);
                    }
                }
            }

            if (lelaer?.HybridBanner is { } hybridBanner)
            {
                foreach ((string name, uint count) in hybridBanner.ItemCounts)
                {
                    if (index.TryResolveAvatarId(name, null, null, out AvatarId avatarId))
                    {
                        chronicledMap[avatarId.Value] = Math.Max(chronicledMap.GetValueOrDefault(avatarId.Value), count);
                    }
                    else if (index.TryResolveWeaponId(name, out WeaponId weaponId))
                    {
                        chronicledMap[weaponId.Value] = Math.Max(chronicledMap.GetValueOrDefault(weaponId.Value), count);
                    }
                }
            }

            if (ev1Map.Count == 0 && ev2Map.Count == 0 && weaponMap.Count == 0 && chronicledMap.Count == 0)
            {
                return null;
            }

            GachaEventStatistics result = new()
            {
                AvatarEvent = ToItemCountList(ev1Map),
                AvatarEvent2 = ToItemCountList(ev2Map),
                WeaponEvent = ToItemCountList(weaponMap),
                Chronicled = ToItemCountList(chronicledMap),
            };

            memoryCache.Set(cacheKey, result, TimeSpan.FromMinutes(20));
            return result;
        }
        finally
        {
            eventStatsGate.Release();
        }
    }

    private async ValueTask<IReadOnlyList<int>> GetCandidateBannerIdsAsync(GachaDistributionType type, CancellationToken token)
    {
        if (type is GachaDistributionType.Standard)
        {
            return [StandardBannerId];
        }

        PublicDataParsers.ParsedPaimonMoeBannerIds catalog = await GetPaimonBannerIdsAsync(token).ConfigureAwait(false);
        return type switch
        {
            GachaDistributionType.AvatarEvent => catalog.CharacterBannerIds.Count > 0 ? catalog.CharacterBannerIds : FallbackCharacterBannerIds,
            GachaDistributionType.WeaponEvent => catalog.WeaponBannerIds.Count > 0 ? catalog.WeaponBannerIds : FallbackWeaponBannerIds,
            GachaDistributionType.Chronicled => catalog.ChronicledBannerIds.Count > 0 ? catalog.ChronicledBannerIds : FallbackChronicledBannerIds,
            _ => [],
        };
    }

    private async ValueTask<PublicDataParsers.ParsedPaimonMoeBannerIds> GetPaimonBannerIdsAsync(CancellationToken token)
    {
        const string cacheKey = "PublicGachaStatisticsProvider.PaimonBannerIds.v1";
        if (memoryCache.TryGetValue(cacheKey, out PublicDataParsers.ParsedPaimonMoeBannerIds? cached) && cached is not null)
        {
            return cached;
        }

        await bannerCatalogGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (memoryCache.TryGetValue(cacheKey, out cached) && cached is not null)
            {
                return cached;
            }

            string? js = await TryGetStringAsync(PaimonBannersJsUrl, TimeSpan.FromSeconds(8), token).ConfigureAwait(false);
            PublicDataParsers.ParsedPaimonMoeBannerIds parsed = js is not null
                ? PublicDataParsers.ParsePaimonMoeBannerIds(js)
                : new(FallbackCharacterBannerIds, FallbackWeaponBannerIds, FallbackChronicledBannerIds);

            memoryCache.Set(cacheKey, parsed, TimeSpan.FromHours(6));
            return parsed;
        }
        finally
        {
            bannerCatalogGate.Release();
        }
    }

    private async ValueTask<PublicDataParsers.ParsedPaimonMoeWish?> TryFetchPaimonWishAsync(int bannerId, int maxPull, CancellationToken token)
    {
        string url = string.Format(CultureInfo.InvariantCulture, PaimonWishUrlTemplate, bannerId);
        string? json = await TryGetStringAsync(url, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
        if (json is not null && PublicDataParsers.TryParsePaimonMoeWish(json, maxPull, out PublicDataParsers.ParsedPaimonMoeWish? wish))
        {
            return wish;
        }

        return null;
    }

    private async ValueTask<PublicDataParsers.ParsedLelaerGachaStats?> TryFetchLelaerGachaStatsAsync(CancellationToken token)
    {
        foreach (string host in LelaerGachaHosts)
        {
            string url = $"{host}/ys/getGachaStats.php?lang=zh-Hans";
            string? json = await TryGetStringAsync(url, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
            if (json is not null && PublicDataParsers.TryParseLelaerGachaStats(json, out PublicDataParsers.ParsedLelaerGachaStats? stats) && stats is not null)
            {
                return stats;
            }
        }

        return null;
    }

    private async ValueTask<string?> TryGetStringAsync(string url, TimeSpan timeoutDuration, CancellationToken token)
    {
        try
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(timeoutDuration);
            using HttpClient client = httpClientFactory.CreateClient();
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("Snap.Hutao.Remastered-Archive/0.1.2");
            using HttpResponseMessage response = await client.SendAsync(request, HttpCompletionOption.ResponseContentRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Public gacha statistics request failed for {Url}", url);
            return null;
        }
    }

    private static bool WishMatchesEvent(PublicDataParsers.ParsedPaimonMoeWish wish, GachaEvent gachaEvent, PublicMetadataIndex.Snapshot index)
    {
        foreach (PublicDataParsers.ParsedPaimonMoeWishItem item in wish.Items)
        {
            if (item.Type.Equals("character", StringComparison.OrdinalIgnoreCase)
                && index.TryResolveAvatarId(null, item.Slug, null, out AvatarId id)
                && gachaEvent.UpOrangeList.Contains(id.Value))
            {
                return true;
            }
        }

        return false;
    }

    private static void MergePaimonItems(PublicDataParsers.ParsedPaimonMoeWish wish, PublicMetadataIndex.Snapshot index, Dictionary<uint, uint> target)
    {
        foreach (PublicDataParsers.ParsedPaimonMoeWishItem item in wish.Items)
        {
            if (item.Type.Equals("character", StringComparison.OrdinalIgnoreCase))
            {
                if (index.TryResolveAvatarId(null, item.Slug, null, out AvatarId avatarId))
                {
                    target[avatarId.Value] = target.GetValueOrDefault(avatarId.Value) + item.Count;
                }
            }
            else if (item.Type.Equals("weapon", StringComparison.OrdinalIgnoreCase))
            {
                if (index.TryResolveWeaponId(item.Slug, out WeaponId weaponId))
                {
                    target[weaponId.Value] = target.GetValueOrDefault(weaponId.Value) + item.Count;
                }
            }
        }
    }

    private static List<ItemCount> ToItemCountList(Dictionary<uint, uint> map)
    {
        return [.. map.OrderByDescending(static kv => kv.Value).Select(static kv => new ItemCount { Item = kv.Key, Count = kv.Value })];
    }
}
