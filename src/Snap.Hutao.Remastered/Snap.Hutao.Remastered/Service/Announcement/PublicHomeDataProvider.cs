// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Extensions.Caching.Memory;
using Snap.Hutao.Remastered.Model.Intrinsic;
using Snap.Hutao.Remastered.Web.Endpoint.Hutao;
using Snap.Hutao.Remastered.Web.Hoyolab.Takumi.GameRecord.ActCalendar;
using Snap.Hutao.Remastered.Web.Hutao.PublicData;
using System.Collections.Immutable;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Service.Announcement;

[Service(ServiceLifetime.Singleton)]
public sealed partial class PublicHomeDataProvider
{
    private const string EnneadCalendarUrl = "https://api.ennead.cc/mihoyo/genshin/calendar";
    private const string YattaAvatarUrlTemplate = "https://gi.yatta.moe/api/v2/{0}/avatar";
    private const string HoYoLabSignInHomeTemplate = "https://sg-hk4e-api.hoyolab.com/event/sol/home?lang={0}&act_id=e202102251931481";
    private static readonly Uri DefaultStrategyUri = new("https://ys.mihoyo.com/");
    private static readonly Uri DefaultPrimogemIconUri = new("https://htserver.wdg12.work/static/raw/ItemIcon/UI_ItemIcon_201.png");

    private readonly IHttpClientFactory httpClientFactory;
    private readonly IMemoryCache memoryCache;
    private readonly ILogger<PublicHomeDataProvider> logger;
    private readonly SemaphoreSlim calendarGate = new(1, 1);
    private readonly SemaphoreSlim yattaGate = new(1, 1);
    private readonly SemaphoreSlim signInGate = new(1, 1);

    [GeneratedConstructor]
    public partial PublicHomeDataProvider(IServiceProvider serviceProvider);

    public async ValueTask<ActCalendar?> GetPublicActCalendarAsync(CancellationToken token = default)
    {
        const string cacheKey = "PublicHomeDataProvider.ActCalendar.v1";
        if (memoryCache.TryGetValue(cacheKey, out ActCalendar? cached))
        {
            return cached;
        }

        await calendarGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (memoryCache.TryGetValue(cacheKey, out cached))
            {
                return cached;
            }

            string? json = await TryGetStringAsync(EnneadCalendarUrl, TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
            if (json is null || !PublicDataParsers.TryParseEnneadCalendar(json, out PublicDataParsers.ParsedEnneadCalendar? parsed) || parsed is null)
            {
                return null;
            }

            ActCalendar calendar = BuildActCalendar(parsed, DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            memoryCache.Set(cacheKey, calendar, TimeSpan.FromMinutes(20));
            return calendar;
        }
        finally
        {
            calendarGate.Release();
        }
    }

    public async ValueTask<IReadOnlyList<PublicDataParsers.ParsedYattaAvatar>> GetYattaAvatarsAsync(string? localeName, CancellationToken token = default)
    {
        string lang = IsChineseLocale(localeName) ? "chs" : "en";
        string cacheKey = $"PublicHomeDataProvider.YattaAvatars.{lang}";
        if (memoryCache.TryGetValue(cacheKey, out IReadOnlyList<PublicDataParsers.ParsedYattaAvatar>? cached) && cached is not null)
        {
            return cached;
        }

        await yattaGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (memoryCache.TryGetValue(cacheKey, out cached) && cached is not null)
            {
                return cached;
            }

            string url = string.Format(System.Globalization.CultureInfo.InvariantCulture, YattaAvatarUrlTemplate, lang);
            string? json = await TryGetStringAsync(url, TimeSpan.FromSeconds(8), token).ConfigureAwait(false);
            if (json is not null && PublicDataParsers.TryParseYattaAvatars(json, out IReadOnlyList<PublicDataParsers.ParsedYattaAvatar> parsed) && parsed.Count > 0)
            {
                memoryCache.Set(cacheKey, parsed, TimeSpan.FromHours(6));
                return parsed;
            }

            return [];
        }
        finally
        {
            yattaGate.Release();
        }
    }

    public async ValueTask<PublicDataParsers.ParsedSignInHome?> GetPublicSignInHomeAsync(string? languageCode, CancellationToken token = default)
    {
        string lang = string.IsNullOrWhiteSpace(languageCode) ? "zh-cn" : languageCode.ToLowerInvariant();
        string cacheKey = $"PublicHomeDataProvider.SignInHome.{lang}";
        if (memoryCache.TryGetValue(cacheKey, out PublicDataParsers.ParsedSignInHome? cached))
        {
            return cached;
        }

        await signInGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (memoryCache.TryGetValue(cacheKey, out cached))
            {
                return cached;
            }

            string url = string.Format(System.Globalization.CultureInfo.InvariantCulture, HoYoLabSignInHomeTemplate, Uri.EscapeDataString(lang));
            string? json = await TryGetStringAsync(url, TimeSpan.FromSeconds(8), token).ConfigureAwait(false);
            if (json is not null && PublicDataParsers.TryParseHoYoLabSignInHome(json, out PublicDataParsers.ParsedSignInHome? parsed) && parsed is not null)
            {
                memoryCache.Set(cacheKey, parsed, TimeSpan.FromHours(2));
                return parsed;
            }

            return null;
        }
        finally
        {
            signInGate.Release();
        }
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
            logger.LogWarning(ex, "Public home data request failed for {Url}", url);
            return null;
        }
    }

    private static ActCalendar BuildActCalendar(PublicDataParsers.ParsedEnneadCalendar parsed, long nowUnix)
    {
        ImmutableArray<CardPool>.Builder avatarPools = ImmutableArray.CreateBuilder<CardPool>();
        ImmutableArray<CardPool>.Builder weaponPools = ImmutableArray.CreateBuilder<CardPool>();
        ImmutableArray<CardPool>.Builder mixedPools = ImmutableArray.CreateBuilder<CardPool>();

        foreach (PublicDataParsers.ParsedEnneadBanner banner in parsed.Banners)
        {
            if (banner.EndTime <= nowUnix)
            {
                continue;
            }

            bool isUpcoming = banner.StartTime > nowUnix;
            int countdown = (int)Math.Clamp((isUpcoming ? banner.StartTime : banner.EndTime) - nowUnix, 0, int.MaxValue);
            CardPoolStatus status = isUpcoming ? CardPoolStatus.Upcoming : CardPoolStatus.Ongoing;

            ImmutableArray<CardPoolAvatar> avatars = [.. banner.Characters.Select(static c => new CardPoolAvatar
            {
                Id = c.Id,
                Name = c.Name,
                Icon = ToSafeUri(c.Icon, StaticResourcesEndpoints.UIIconNone),
                Rarity = ToQualityType(c.Rarity),
                Element = ParseElement(c.Element),
                IsInvisible = false,
            })];

            ImmutableArray<CardPoolWeapon> weapons = [.. banner.Weapons.Select(static w => new CardPoolWeapon
            {
                Id = w.Id,
                Name = w.Name,
                Icon = ToSafeUri(w.Icon, StaticResourcesEndpoints.UIItemIconNone),
                Rarity = ToQualityType(w.Rarity),
                WikiUrl = DefaultStrategyUri,
            })];

            CardPoolType poolType = (avatars.Length > 0, weapons.Length > 0) switch
            {
                (true, true) => CardPoolType.Mixed,
                (false, true) => CardPoolType.Weapon,
                _ => CardPoolType.Avatar,
            };

            CardPool pool = new()
            {
                PoolId = banner.Id,
                VersionName = string.IsNullOrWhiteSpace(banner.Version) ? "Genshin" : banner.Version,
                PoolName = banner.Name,
                PoolType = poolType,
                Avatars = avatars,
                Weapons = weapons,
                StartTimestamp = banner.StartTime,
                EndTimestamp = banner.EndTime,
                JumpUrl = DefaultStrategyUri,
                PoolStatus = status,
                CountdownSeconds = countdown,
            };

            switch (poolType)
            {
                case CardPoolType.Weapon:
                    weaponPools.Add(pool);
                    break;
                case CardPoolType.Mixed:
                    mixedPools.Add(pool);
                    break;
                default:
                    avatarPools.Add(pool);
                    break;
            }
        }

        ImmutableArray<Act>.Builder acts = ImmutableArray.CreateBuilder<Act>();
        foreach (PublicDataParsers.ParsedEnneadEvent ev in parsed.Events)
        {
            if (ev.EndTime <= nowUnix)
            {
                continue;
            }

            bool isUpcoming = ev.StartTime > nowUnix;
            int countdown = (int)Math.Clamp((isUpcoming ? ev.StartTime : ev.EndTime) - nowUnix, 0, int.MaxValue);
            ActStatus status = isUpcoming ? ActStatus.Upcoming : ActStatus.Ongoing;

            ImmutableArray<ActReward> rewards = [.. ev.Rewards.Select(static r => new ActReward
            {
                ItemId = r.Id,
                Name = r.Name,
                Icon = ToSafeUri(r.Icon, DefaultPrimogemIconUri),
                WikiUrl = DefaultStrategyUri,
                Number = r.Amount,
                Rarity = ToQualityType(r.Rarity),
                HomePageShow = true,
            })];

            if (rewards.IsDefaultOrEmpty)
            {
                rewards =
                [
                    new ActReward
                    {
                        ItemId = 201U,
                        Name = "Primogem",
                        Icon = DefaultPrimogemIconUri,
                        WikiUrl = DefaultStrategyUri,
                        Number = 0,
                        Rarity = QualityType.QUALITY_ORANGE,
                        HomePageShow = true,
                    },
                ];
            }

            acts.Add(new ActOther
            {
                Id = ev.Id,
                Name = ev.Name,
                StartTimestamp = ev.StartTime,
                EndTimestamp = ev.EndTime,
                Description = ev.Description,
                Strategy = DefaultStrategyUri,
                CountdownSeconds = countdown,
                Status = status,
                RewardList = rewards,
                IsFinished = false,
                OtherActDetail = new(),
            });
        }

        return new()
        {
            AvatarCardPoolList = avatarPools.ToImmutable(),
            WeaponCardPoolList = weaponPools.ToImmutable(),
            MixedCardPoolList = mixedPools.ToImmutable(),
            SelectedAvatarCardPoolList = [],
            SelectedMixedCardPoolList = [],
            ActList = acts.ToImmutable(),
            FixedActList = [],
            SelectedActList = [],
        };
    }

    private static bool IsChineseLocale(string? localeName)
    {
        return string.IsNullOrWhiteSpace(localeName)
            || localeName.StartsWith("CH", StringComparison.OrdinalIgnoreCase)
            || localeName.StartsWith("ZH", StringComparison.OrdinalIgnoreCase);
    }

    private static Uri ToSafeUri(string? url, Uri fallback)
    {
        return Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) ? uri : fallback;
    }

    private static QualityType ToQualityType(int rarity)
    {
        return rarity switch
        {
            5 => QualityType.QUALITY_ORANGE,
            4 => QualityType.QUALITY_PURPLE,
            3 => QualityType.QUALITY_BLUE,
            2 => QualityType.QUALITY_GREEN,
            1 => QualityType.QUALITY_WHITE,
            _ => QualityType.QUALITY_PURPLE,
        };
    }

    private static ElementName ParseElement(string? element)
    {
        return Enum.TryParse<ElementName>(element, ignoreCase: true, out ElementName parsed)
            ? parsed
            : ElementName.None;
    }
}
