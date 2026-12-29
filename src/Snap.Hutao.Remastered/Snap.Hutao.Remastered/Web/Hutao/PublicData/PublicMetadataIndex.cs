// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Extensions.Caching.Memory;
using Snap.Hutao.Remastered.Model.Metadata.Avatar;
using Snap.Hutao.Remastered.Model.Metadata.Reliquary;
using Snap.Hutao.Remastered.Model.Metadata.Weapon;
using Snap.Hutao.Remastered.Model.Primitive;
using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.Service.Metadata;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction;
using System.Collections.Immutable;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Web.Hutao.PublicData;

[Service(ServiceLifetime.Singleton)]
public sealed partial class PublicMetadataIndex
{
    private const string YattaChsAvatarUrl = "https://gi.yatta.moe/api/v2/chs/avatar";
    private const string YattaEnAvatarUrl = "https://gi.yatta.moe/api/v2/en/avatar";
    private const string YattaChsWeaponUrl = "https://gi.yatta.moe/api/v2/chs/weapon";
    private const string YattaEnWeaponUrl = "https://gi.yatta.moe/api/v2/en/weapon";
    private const string YattaChsReliquaryUrl = "https://gi.yatta.moe/api/v2/chs/reliquary";
    private const string YattaEnReliquaryUrl = "https://gi.yatta.moe/api/v2/en/reliquary";

    private readonly IMetadataService metadataService;
    private readonly IHttpClientFactory httpClientFactory;
    private readonly IMemoryCache memoryCache;
    private readonly ILogger<PublicMetadataIndex> logger;
    private readonly SemaphoreSlim buildGate = new(1, 1);

    [GeneratedConstructor]
    public partial PublicMetadataIndex(IServiceProvider serviceProvider);

    public async ValueTask<Snapshot?> GetSnapshotAsync(CancellationToken token = default)
    {
        const string cacheKey = "PublicMetadataIndex.Snapshot.v1";
        if (memoryCache.TryGetValue(cacheKey, out Snapshot? cached) && cached is not null)
        {
            return cached;
        }

        await buildGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (memoryCache.TryGetValue(cacheKey, out cached) && cached is not null)
            {
                return cached;
            }

            if (!await metadataService.InitializeAsync().ConfigureAwait(false))
            {
                return null;
            }

            HutaoSpiralAbyssStatisticsMetadataContext context = await metadataService
                .GetContextAsync<HutaoSpiralAbyssStatisticsMetadataContext>(token)
                .ConfigureAwait(false);

            Dictionary<string, AvatarId> avatarByName = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, AvatarId> avatarByIcon = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, WeaponId> weaponByName = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, ExtendedEquipAffixId> reliquaryByName = new(StringComparer.OrdinalIgnoreCase);
            List<(string NormalizedName, ExtendedEquipAffixId Id)> reliquaryList = [];

            foreach ((AvatarId id, Avatar avatar) in context.IdAvatarMap)
            {
                AddNormalized(avatarByName, avatar.Name, id);
                if (!string.IsNullOrWhiteSpace(avatar.Icon))
                {
                    avatarByIcon.TryAdd(avatar.Icon, id);
                    if (avatar.Icon.StartsWith("UI_AvatarIcon_", StringComparison.OrdinalIgnoreCase))
                    {
                        string suffix = avatar.Icon["UI_AvatarIcon_".Length..];
                        AddNormalized(avatarByName, suffix, id);
                    }
                }
            }

            foreach ((WeaponId id, Weapon weapon) in context.IdWeaponMap)
            {
                AddNormalized(weaponByName, weapon.Name, id);
            }

            foreach ((ExtendedEquipAffixId extId, ReliquarySet set) in context.ExtendedIdReliquarySetMap)
            {
                string norm = PublicDataParsers.NormalizeName(set.Name);
                if (!string.IsNullOrEmpty(norm) && reliquaryByName.TryAdd(norm, extId))
                {
                    reliquaryList.Add((norm, extId));
                }
            }

            // Supplement cross-language names (Chinese + English slugs/routes) via Yatta,
            // strictly constrained to IDs that exist in the local metadata context.
            Task<string?> chsAvTask = TryFetchAsync(YattaChsAvatarUrl, token);
            Task<string?> enAvTask = TryFetchAsync(YattaEnAvatarUrl, token);
            Task<string?> chsWpTask = TryFetchAsync(YattaChsWeaponUrl, token);
            Task<string?> enWpTask = TryFetchAsync(YattaEnWeaponUrl, token);
            Task<string?> chsRqTask = TryFetchAsync(YattaChsReliquaryUrl, token);
            Task<string?> enRqTask = TryFetchAsync(YattaEnReliquaryUrl, token);

            await Task.WhenAll(chsAvTask, enAvTask, chsWpTask, enWpTask, chsRqTask, enRqTask).ConfigureAwait(false);

            MergeYattaAvatars(chsAvTask.Result, context.IdAvatarMap, avatarByName, avatarByIcon);
            MergeYattaAvatars(enAvTask.Result, context.IdAvatarMap, avatarByName, avatarByIcon);
            MergeYattaWeapons(chsWpTask.Result, context.IdWeaponMap, weaponByName);
            MergeYattaWeapons(enWpTask.Result, context.IdWeaponMap, weaponByName);
            MergeYattaReliquaries(chsRqTask.Result, context.ExtendedIdReliquarySetMap, reliquaryByName, reliquaryList);
            MergeYattaReliquaries(enRqTask.Result, context.ExtendedIdReliquarySetMap, reliquaryByName, reliquaryList);

            AddCommonAliases(context.IdAvatarMap, avatarByName);

            Snapshot snapshot = new(
                context.IdAvatarMap,
                context.IdWeaponMap,
                context.ExtendedIdReliquarySetMap,
                avatarByName,
                avatarByIcon,
                weaponByName,
                reliquaryByName,
                reliquaryList);

            memoryCache.Set(cacheKey, snapshot, TimeSpan.FromHours(6));
            return snapshot;
        }
        finally
        {
            buildGate.Release();
        }
    }

    private async Task<string?> TryFetchAsync(string url, CancellationToken token)
    {
        try
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(8));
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
            logger.LogDebug(ex, "Optional Yatta metadata supplement failed for {Url}", url);
            return null;
        }
    }

    private static void MergeYattaAvatars(
        string? json,
        ImmutableDictionary<AvatarId, Avatar> localMap,
        Dictionary<string, AvatarId> byName,
        Dictionary<string, AvatarId> byIcon)
    {
        if (json is null || !PublicDataParsers.TryParseYattaAvatars(json, out IReadOnlyList<PublicDataParsers.ParsedYattaAvatar> avatars))
        {
            return;
        }

        foreach (PublicDataParsers.ParsedYattaAvatar a in avatars)
        {
            AvatarId id = a.Id;
            if (!localMap.ContainsKey(id))
            {
                continue;
            }

            AddNormalized(byName, a.Name, id);
            AddNormalized(byName, a.Route, id);
            if (!string.IsNullOrWhiteSpace(a.Icon))
            {
                byIcon.TryAdd(a.Icon, id);
            }
        }
    }

    private static void MergeYattaWeapons(
        string? json,
        ImmutableDictionary<WeaponId, Weapon> localMap,
        Dictionary<string, WeaponId> byName)
    {
        if (json is null || !PublicDataParsers.TryParseYattaNamedItems(json, out IReadOnlyList<PublicDataParsers.ParsedYattaNamedItem> weapons))
        {
            return;
        }

        foreach (PublicDataParsers.ParsedYattaNamedItem w in weapons)
        {
            WeaponId id = w.Id;
            if (!localMap.ContainsKey(id))
            {
                continue;
            }

            AddNormalized(byName, w.Name, id);
            AddNormalized(byName, w.Route, id);
        }
    }

    private static void MergeYattaReliquaries(
        string? json,
        ImmutableDictionary<ExtendedEquipAffixId, ReliquarySet> localMap,
        Dictionary<string, ExtendedEquipAffixId> byName,
        List<(string NormalizedName, ExtendedEquipAffixId Id)> list)
    {
        if (json is null || !PublicDataParsers.TryParseYattaNamedItems(json, out IReadOnlyList<PublicDataParsers.ParsedYattaNamedItem> sets))
        {
            return;
        }

        // Map setId -> ExtendedEquipAffixId via local metadata ReliquarySet.SetId
        Dictionary<uint, ExtendedEquipAffixId> bySetId = [];
        foreach ((ExtendedEquipAffixId extId, ReliquarySet metaSet) in localMap)
        {
            bySetId.TryAdd(metaSet.SetId.Value, extId);
        }

        foreach (PublicDataParsers.ParsedYattaNamedItem s in sets)
        {
            if (!bySetId.TryGetValue(s.Id, out ExtendedEquipAffixId extId))
            {
                continue;
            }

            string normName = PublicDataParsers.NormalizeName(s.Name);
            if (!string.IsNullOrEmpty(normName) && byName.TryAdd(normName, extId))
            {
                list.Add((normName, extId));
            }

            string normRoute = PublicDataParsers.NormalizeName(s.Route);
            if (!string.IsNullOrEmpty(normRoute) && byName.TryAdd(normRoute, extId))
            {
                list.Add((normRoute, extId));
            }
        }
    }

    private static void AddCommonAliases(ImmutableDictionary<AvatarId, Avatar> localMap, Dictionary<string, AvatarId> byName)
    {
        (string Alias, uint Id)[] aliases =
        [
            ("公子", 10000033U),
            ("childe", 10000033U),
            ("雷神", 10000052U),
            ("草神", 10000073U),
            ("水神", 10000089U),
            ("火神", 10000106U),
            ("散兵", 10000075U),
            ("仆人", 10000096U),
            ("万叶", 10000047U),
            ("kazuha", 10000047U),
            ("ayaka", 10000002U),
            ("ayato", 10000066U),
            ("kokomi", 10000054U),
            ("itto", 10000057U),
            ("sara", 10000056U),
            ("shinobu", 10000065U),
            ("heizou", 10000059U),
            ("raiden", 10000052U),
            ("yae", 10000058U),
            ("旅行者", 10000007U),
            ("traveler", 10000007U),
            ("lumine", 10000007U),
            ("aether", 10000005U),
        ];

        foreach ((string alias, uint idValue) in aliases)
        {
            AvatarId id = idValue;
            if (localMap.ContainsKey(id))
            {
                AddNormalized(byName, alias, id);
            }
        }
    }

    private static void AddNormalized<T>(Dictionary<string, T> map, string? rawName, T id)
    {
        string norm = PublicDataParsers.NormalizeName(rawName);
        if (!string.IsNullOrEmpty(norm))
        {
            map.TryAdd(norm, id);
        }
    }

    public sealed class Snapshot
    {
        private readonly Dictionary<string, AvatarId> avatarByName;
        private readonly Dictionary<string, AvatarId> avatarByIcon;
        private readonly Dictionary<string, WeaponId> weaponByName;
        private readonly Dictionary<string, ExtendedEquipAffixId> reliquaryByName;
        private readonly List<(string NormalizedName, ExtendedEquipAffixId Id)> reliquaryList;

        public Snapshot(
            ImmutableDictionary<AvatarId, Avatar> idAvatarMap,
            ImmutableDictionary<WeaponId, Weapon> idWeaponMap,
            ImmutableDictionary<ExtendedEquipAffixId, ReliquarySet> extendedIdReliquarySetMap,
            Dictionary<string, AvatarId> avatarByName,
            Dictionary<string, AvatarId> avatarByIcon,
            Dictionary<string, WeaponId> weaponByName,
            Dictionary<string, ExtendedEquipAffixId> reliquaryByName,
            List<(string NormalizedName, ExtendedEquipAffixId Id)> reliquaryList)
        {
            IdAvatarMap = idAvatarMap;
            IdWeaponMap = idWeaponMap;
            ExtendedIdReliquarySetMap = extendedIdReliquarySetMap;
            this.avatarByName = avatarByName;
            this.avatarByIcon = avatarByIcon;
            this.weaponByName = weaponByName;
            this.reliquaryByName = reliquaryByName;
            this.reliquaryList = reliquaryList;
        }

        public ImmutableDictionary<AvatarId, Avatar> IdAvatarMap { get; }

        public ImmutableDictionary<WeaponId, Weapon> IdWeaponMap { get; }

        public ImmutableDictionary<ExtendedEquipAffixId, ReliquarySet> ExtendedIdReliquarySetMap { get; }

        public bool TryResolveAvatarId(string? name, string? englishName, string? avatarUrl, out AvatarId id)
        {
            if (PublicDataParsers.ExtractAvatarIconKey(avatarUrl) is { } iconKey && avatarByIcon.TryGetValue(iconKey, out id))
            {
                return true;
            }

            if (TryLookupNormalized(avatarByName, name, out id))
            {
                return true;
            }

            if (TryLookupNormalized(avatarByName, englishName, out id))
            {
                return true;
            }

            if (!string.IsNullOrWhiteSpace(name) && name.Contains("旅行者", StringComparison.Ordinal))
            {
                if (IdAvatarMap.ContainsKey(10000007U))
                {
                    id = 10000007U;
                    return true;
                }

                if (IdAvatarMap.ContainsKey(10000005U))
                {
                    id = 10000005U;
                    return true;
                }
            }

            id = default;
            return false;
        }

        public bool TryResolveWeaponId(string? name, out WeaponId id)
        {
            return TryLookupNormalized(weaponByName, name, out id);
        }

        public bool TryResolveReliquarySetId(string? setName, out ExtendedEquipAffixId extId)
        {
            string norm = PublicDataParsers.NormalizeName(setName);
            if (string.IsNullOrEmpty(norm))
            {
                extId = default;
                return false;
            }

            if (reliquaryByName.TryGetValue(norm, out extId) && ExtendedIdReliquarySetMap.ContainsKey(extId))
            {
                return true;
            }

            // Fall back to unique substring match (e.g. shortened Chinese set names)
            ExtendedEquipAffixId? match = null;
            foreach ((string candidateName, ExtendedEquipAffixId candidateId) in reliquaryList)
            {
                if (candidateName.Contains(norm, StringComparison.OrdinalIgnoreCase)
                    || norm.Contains(candidateName, StringComparison.OrdinalIgnoreCase))
                {
                    if (match is not null && match.Value != candidateId)
                    {
                        match = null;
                        break;
                    }

                    match = candidateId;
                }
            }

            if (match is { } resolved && ExtendedIdReliquarySetMap.ContainsKey(resolved))
            {
                extId = resolved;
                return true;
            }

            extId = default;
            return false;
        }

        private static bool TryLookupNormalized<T>(Dictionary<string, T> map, string? rawName, out T value)
        {
            string norm = PublicDataParsers.NormalizeName(rawName);
            if (!string.IsNullOrEmpty(norm) && map.TryGetValue(norm, out value!))
            {
                return true;
            }

            value = default!;
            return false;
        }
    }
}
