// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Microsoft.Extensions.Caching.Memory;
using Snap.Hutao.Remastered.Model.Intrinsic;
using Snap.Hutao.Remastered.Model.Metadata;
using Snap.Hutao.Remastered.Model.Metadata.Avatar;
using Snap.Hutao.Remastered.Model.Metadata.Converter;
using Snap.Hutao.Remastered.Model.Metadata.Item;
using Snap.Hutao.Remastered.Model.Metadata.Weapon;
using Snap.Hutao.Remastered.Model.Primitive;
using Snap.Hutao.Remastered.Service.Metadata;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction.ImmutableArray;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction.ImmutableDictionary;
using Snap.Hutao.Remastered.Web.Endpoint.Hutao;
using Snap.Hutao.Remastered.Web.Hoyolab.Hk4e.Event.GachaInfo;
using Snap.Hutao.Remastered.Web.Hoyolab.Takumi.GameRecord.ActCalendar;
using Snap.Hutao.Remastered.Web.Hutao.PublicData;
using System.Collections.Immutable;
using System.Globalization;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Service.Announcement;

[Service(ServiceLifetime.Singleton)]
public sealed partial class PublicHomeDataProvider
{
    private const string EnneadCalendarUrl = "https://api.ennead.cc/mihoyo/genshin/calendar";
    private const string YattaAvatarUrlTemplate = "https://gi.yatta.moe/api/v2/{0}/avatar";
    private const string ObcCalendarPrimaryUrl = "https://api-static.mihoyo.com/common/blackboard/ys_obc/v1/get_activity_calendar?app_sn=ys_obc";
    private const string ObcCalendarFallbackUrl = "https://api-takumi.mihoyo.com/common/blackboard/ys_obc/v1/get_activity_calendar?app_sn=ys_obc";
    private const string CnAnnListPrimaryUrl = "https://hk4e-ann-api.mihoyo.com/common/hk4e_cn/announcement/api/getAnnList?game=hk4e&game_biz=hk4e_cn&lang=zh-cn&bundle_id=hk4e_cn&platform=pc&region=cn_gf01&level=55&uid=100000000";
    private const string CnAnnListFallbackUrl = "https://hk4e-api-static.mihoyo.com/common/hk4e_cn/announcement/api/getAnnList?game=hk4e&game_biz=hk4e_cn&lang=zh-cn&bundle_id=hk4e_cn&platform=pc&region=cn_gf01&level=55&uid=100000000";
    private const string CnSignInHomeUrl = "https://api-takumi.mihoyo.com/event/luna/home?lang=zh-cn&act_id=e202311201442471";
    private const string OsSignInHomeTemplate = "https://sg-hk4e-api.hoyolab.com/event/sol/home?lang={0}&act_id=e202102251931481";

    private static readonly Uri DefaultStrategyUri = new("https://ys.mihoyo.com/");
    private static readonly Uri DefaultPrimogemIconUri = new("https://htserver.wdg12.work/static/raw/ItemIcon/UI_ItemIcon_201.png");

    private readonly IMetadataService metadataService;
    private readonly IHttpClientFactory httpClientFactory;
    private readonly IMemoryCache memoryCache;
    private readonly ILogger<PublicHomeDataProvider> logger;
    private readonly SemaphoreSlim calendarGate = new(1, 1);
    private readonly SemaphoreSlim birthdayGate = new(1, 1);
    private readonly SemaphoreSlim signInGate = new(1, 1);

    [GeneratedConstructor]
    public partial PublicHomeDataProvider(IServiceProvider serviceProvider);

    public sealed record PublicBirthdayEntry(
        uint? Id,
        string Name,
        int BirthMonth,
        int BirthDay,
        string IconUrl,
        int Rank);

    public static bool IsChineseLocale(string? localeName)
    {
        if (!string.IsNullOrWhiteSpace(localeName))
        {
            return localeName.StartsWith("CH", StringComparison.OrdinalIgnoreCase)
                || localeName.StartsWith("ZH", StringComparison.OrdinalIgnoreCase);
        }

        string ui = CultureInfo.CurrentUICulture.Name;
        return string.IsNullOrWhiteSpace(ui) || ui.StartsWith("zh", StringComparison.OrdinalIgnoreCase);
    }

    public async ValueTask<ActCalendar?> GetPublicActCalendarAsync(string? localeName = null, CancellationToken token = default)
    {
        bool isChinese = IsChineseLocale(localeName);
        string cacheKey = $"PublicHomeDataProvider.ActCalendar.v2.{(isChinese ? "zh" : "intl")}";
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

            HomeCalendarMetadataContext? meta = await TryGetMetadataContextAsync(token).ConfigureAwait(false);
            long nowUnix = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            ActCalendar? calendar = isChinese
                ? await BuildChineseActCalendarAsync(meta, nowUnix, token).ConfigureAwait(false)
                : await BuildInternationalActCalendarAsync(meta, nowUnix, token).ConfigureAwait(false);

            if (calendar is not null)
            {
                memoryCache.Set(cacheKey, calendar, TimeSpan.FromMinutes(20));
            }

            return calendar;
        }
        finally
        {
            calendarGate.Release();
        }
    }

    public async ValueTask<IReadOnlyList<PublicBirthdayEntry>> GetPublicBirthdaysAsync(string? localeName, CancellationToken token = default)
    {
        bool isChinese = IsChineseLocale(localeName);
        string cacheKey = $"PublicHomeDataProvider.Birthdays.v2.{(isChinese ? "zh" : "en")}";
        if (memoryCache.TryGetValue(cacheKey, out IReadOnlyList<PublicBirthdayEntry>? cached) && cached is not null)
        {
            return cached;
        }

        await birthdayGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            if (memoryCache.TryGetValue(cacheKey, out cached) && cached is not null)
            {
                return cached;
            }

            List<PublicBirthdayEntry> entries = [];
            HashSet<string> seenNames = new(StringComparer.OrdinalIgnoreCase);

            if (isChinese)
            {
                // Chinese UI: prefer official CN OBC calendar first (native Chinese, mainland CDN).
                string? obcJson = await TryGetStringAsync(ObcCalendarPrimaryUrl, TimeSpan.FromSeconds(8), null, token).ConfigureAwait(false)
                    ?? await TryGetStringAsync(ObcCalendarFallbackUrl, TimeSpan.FromSeconds(8), null, token).ConfigureAwait(false);

                if (obcJson is not null
                    && PublicDataParsers.TryParseObcCalendarBirthdays(obcJson, out IReadOnlyList<PublicDataParsers.ParsedObcBirthday> obcBirthdays))
                {
                    foreach (PublicDataParsers.ParsedObcBirthday bd in obcBirthdays)
                    {
                        string norm = PublicDataParsers.NormalizeName(bd.Name);
                        if (!string.IsNullOrEmpty(norm) && seenNames.Add($"{bd.BirthMonth:D2}-{bd.BirthDay:D2}:{norm}"))
                        {
                            entries.Add(new(null, bd.Name, bd.BirthMonth, bd.BirthDay, bd.IconUrl, 5));
                        }
                    }
                }
            }

            // Secondary / international supplement via Yatta (chs for Chinese, en otherwise).
            string yattaLang = isChinese ? "chs" : "en";
            string yattaUrl = string.Format(CultureInfo.InvariantCulture, YattaAvatarUrlTemplate, yattaLang);
            string? yattaJson = await TryGetStringAsync(yattaUrl, TimeSpan.FromSeconds(6), null, token).ConfigureAwait(false);
            if (yattaJson is not null && PublicDataParsers.TryParseYattaAvatars(yattaJson, out IReadOnlyList<PublicDataParsers.ParsedYattaAvatar> yattaAvatars))
            {
                foreach (PublicDataParsers.ParsedYattaAvatar a in yattaAvatars)
                {
                    if (a.BirthMonth is < 1 or > 12 || a.BirthDay is < 1 or > 31)
                    {
                        continue;
                    }

                    string norm = PublicDataParsers.NormalizeName(a.Name);
                    if (!string.IsNullOrEmpty(norm) && seenNames.Add($"{a.BirthMonth:D2}-{a.BirthDay:D2}:{norm}"))
                    {
                        string iconUrl = !string.IsNullOrWhiteSpace(a.Icon) ? $"https://gi.yatta.moe/assets/UI/{a.Icon}.png" : string.Empty;
                        entries.Add(new(a.Id, a.Name, a.BirthMonth, a.BirthDay, iconUrl, a.Rank));
                    }
                }
            }

            if (entries.Count > 0)
            {
                memoryCache.Set(cacheKey, (IReadOnlyList<PublicBirthdayEntry>)entries, TimeSpan.FromHours(6));
            }

            return entries;
        }
        finally
        {
            birthdayGate.Release();
        }
    }

    public async ValueTask<PublicDataParsers.ParsedSignInHome?> GetPublicSignInHomeAsync(string? localeName, string? languageCode, CancellationToken token = default)
    {
        bool isChinese = IsChineseLocale(localeName);
        string lang = string.IsNullOrWhiteSpace(languageCode) ? (isChinese ? "zh-cn" : "en-us") : languageCode.ToLowerInvariant();
        string cacheKey = $"PublicHomeDataProvider.SignInHome.v2.{(isChinese ? "cn" : lang)}";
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

            if (isChinese)
            {
                // Chinese UI: prefer official CN Miyoushe luna sign-in home first.
                Dictionary<string, string> cnHeaders = new() { ["x-rpc-signgame"] = "hk4e" };
                string? cnJson = await TryGetStringAsync(CnSignInHomeUrl, TimeSpan.FromSeconds(8), cnHeaders, token).ConfigureAwait(false);
                if (cnJson is not null && PublicDataParsers.TryParseHoYoLabSignInHome(cnJson, out PublicDataParsers.ParsedSignInHome? cnParsed) && cnParsed is not null)
                {
                    memoryCache.Set(cacheKey, cnParsed, TimeSpan.FromHours(2));
                    return cnParsed;
                }
            }

            string osUrl = string.Format(CultureInfo.InvariantCulture, OsSignInHomeTemplate, Uri.EscapeDataString(lang));
            string? osJson = await TryGetStringAsync(osUrl, TimeSpan.FromSeconds(8), null, token).ConfigureAwait(false);
            if (osJson is not null && PublicDataParsers.TryParseHoYoLabSignInHome(osJson, out PublicDataParsers.ParsedSignInHome? osParsed) && osParsed is not null)
            {
                memoryCache.Set(cacheKey, osParsed, TimeSpan.FromHours(2));
                return osParsed;
            }

            return null;
        }
        finally
        {
            signInGate.Release();
        }
    }

    private async ValueTask<ActCalendar?> BuildChineseActCalendarAsync(HomeCalendarMetadataContext? meta, long nowUnix, CancellationToken token)
    {
        Task<IReadOnlyList<PublicDataParsers.ParsedAnnCalendarItem>> cnAnnTask = FetchCnAnnItemsAsync(token);
        Task<PublicDataParsers.ParsedEnneadCalendar?> enneadTask = FetchEnneadCalendarAsync(TimeSpan.FromSeconds(6), token);

        await Task.WhenAll(cnAnnTask, enneadTask).ConfigureAwait(false);

        IReadOnlyList<PublicDataParsers.ParsedAnnCalendarItem> cnAnns = cnAnnTask.Result;
        PublicDataParsers.ParsedEnneadCalendar? ennead = enneadTask.Result;

        List<PublicDataParsers.ParsedAnnCalendarItem> cnWishes =
        [
            .. cnAnns.Where(a => a.IsWishBanner && a.EndUnix > nowUnix),
        ];

        ImmutableArray<CardPool>.Builder avatarPools = ImmutableArray.CreateBuilder<CardPool>();
        ImmutableArray<CardPool>.Builder weaponPools = ImmutableArray.CreateBuilder<CardPool>();
        ImmutableArray<CardPool>.Builder mixedPools = ImmutableArray.CreateBuilder<CardPool>();

        if (ennead is { Banners.Count: > 0 })
        {
            int charIdx = 0;
            foreach (PublicDataParsers.ParsedEnneadBanner banner in ennead.Banners)
            {
                if (banner.EndTime <= nowUnix)
                {
                    continue;
                }

                ImmutableArray<CardPoolAvatar> avatars = [.. banner.Characters.Select(c => new CardPoolAvatar
                {
                    Id = c.Id,
                    Name = ResolveAvatarName(meta, c.Id, c.Name),
                    Icon = ResolveAvatarIcon(meta, c.Id, c.Icon),
                    Rarity = ToQualityType(c.Rarity),
                    Element = ParseElement(c.Element),
                    IsInvisible = false,
                })];

                ImmutableArray<CardPoolWeapon> weapons = [.. banner.Weapons.Select(w => new CardPoolWeapon
                {
                    Id = w.Id,
                    Name = ResolveWeaponName(meta, w.Id, w.Name),
                    Icon = ResolveWeaponIcon(meta, w.Id, w.Icon),
                    Rarity = ToQualityType(w.Rarity),
                    WikiUrl = DefaultStrategyUri,
                })];

                CardPoolType poolType = (avatars.Length > 0, weapons.Length > 0) switch
                {
                    (true, true) => CardPoolType.Mixed,
                    (false, true) => CardPoolType.Weapon,
                    _ => CardPoolType.Avatar,
                };

                string chinesePoolName = ResolveChineseBannerName(poolType, charIdx, avatars, weapons, cnWishes, meta, nowUnix);
                if (poolType is CardPoolType.Avatar)
                {
                    charIdx++;
                }

                bool isUpcoming = banner.StartTime > nowUnix;
                int countdown = (int)Math.Clamp((isUpcoming ? banner.StartTime : banner.EndTime) - nowUnix, 0, int.MaxValue);
                CardPool pool = new()
                {
                    PoolId = banner.Id,
                    VersionName = string.IsNullOrWhiteSpace(banner.Version) ? "原神" : banner.Version,
                    PoolName = chinesePoolName,
                    PoolType = poolType,
                    Avatars = avatars,
                    Weapons = weapons,
                    StartTimestamp = banner.StartTime,
                    EndTimestamp = banner.EndTime,
                    JumpUrl = DefaultStrategyUri,
                    PoolStatus = isUpcoming ? CardPoolStatus.Upcoming : CardPoolStatus.Ongoing,
                    CountdownSeconds = countdown,
                };

                AddPoolByType(pool, avatarPools, weaponPools, mixedPools);
            }
        }
        else if (meta is not null && !meta.GachaEvents.IsDefaultOrEmpty)
        {
            // Offline/mainland fallback purely from local Chinese metadata + CN announcements
            DateTimeOffset nowDto = DateTimeOffset.FromUnixTimeSeconds(nowUnix);
            IEnumerable<GachaEvent> activeEvents = meta.GachaEvents
                .Where(g => g.To > nowDto && g.From <= nowDto.AddDays(14))
                .OrderBy(g => g.Type)
                .ThenBy(g => g.Order);

            int poolId = 1;
            foreach (GachaEvent gacha in activeEvents)
            {
                CardPool? pool = BuildCardPoolFromMetadata(gacha, meta, nowUnix, poolId++);
                if (pool is not null)
                {
                    AddPoolByType(pool, avatarPools, weaponPools, mixedPools);
                }
            }
        }

        // Fixed endgame challenges (localized to Chinese)
        ImmutableArray<Act>.Builder fixedActs = ImmutableArray.CreateBuilder<Act>();
        PublicDataParsers.ParsedEnneadEvent? enneadHardChallenge = null;
        if (ennead is not null)
        {
            foreach (PublicDataParsers.ParsedEnneadEvent ev in ennead.Events)
            {
                if (ev.EndTime <= nowUnix)
                {
                    continue;
                }

                if (ev.TypeName.Equals("ActTypeHardChallenge", StringComparison.OrdinalIgnoreCase))
                {
                    enneadHardChallenge = ev;
                }

                if (ev.TypeName.Equals("ActTypeTower", StringComparison.OrdinalIgnoreCase)
                    || ev.TypeName.Equals("ActTypeRoleCombat", StringComparison.OrdinalIgnoreCase))
                {
                    string zhName = ev.TypeName.Equals("ActTypeTower", StringComparison.OrdinalIgnoreCase) ? "深境螺旋" : "幻想真境剧诗";
                    fixedActs.Add(CreateActOther(ev.Id, zhName, string.Empty, ev.StartTime, ev.EndTime, nowUnix, BuildLocalizedRewards(ev.Rewards, meta, true)));
                }
            }
        }

        // Limited-time events directly from official CN announcements (100% native Chinese)
        ImmutableArray<Act>.Builder acts = ImmutableArray.CreateBuilder<Act>();
        HashSet<string> addedTitles = new(StringComparer.OrdinalIgnoreCase);
        foreach (PublicDataParsers.ParsedAnnCalendarItem ann in cnAnns)
        {
            if (ann.TypeId != 1 || ann.IsWishBanner || ann.IsShopOrMeta || ann.EndUnix <= nowUnix)
            {
                continue;
            }

            // Skip long-term permanent (> 120 days) guides/events so the calendar highlights time-limited events
            if (ann.StartUnix > 0 && (ann.EndUnix - ann.StartUnix) > 120L * 86400L)
            {
                continue;
            }

            if (!addedTitles.Add(ann.Subtitle))
            {
                continue;
            }

            ImmutableArray<ActReward> rewards = ann.Subtitle.Contains("幽境危战", StringComparison.Ordinal) && enneadHardChallenge is not null
                ? BuildLocalizedRewards(enneadHardChallenge.Rewards, meta, true)
                : BuildDefaultPrimogemRewards(true);

            acts.Add(CreateActOther(ann.AnnId, ann.Subtitle, ann.Title, ann.StartUnix, ann.EndUnix, nowUnix, rewards));
        }

        // Ensure 幽境危战 appears in Chinese even if CN ann list temporarily omitted it
        if (enneadHardChallenge is not null && !addedTitles.Any(static t => t.Contains("幽境危战", StringComparison.Ordinal)))
        {
            acts.Insert(0, CreateActOther(
                enneadHardChallenge.Id,
                "幽境危战",
                "紊乱地脉挑战",
                enneadHardChallenge.StartTime,
                enneadHardChallenge.EndTime,
                nowUnix,
                BuildLocalizedRewards(enneadHardChallenge.Rewards, meta, true)));
        }

        if (avatarPools.Count == 0 && weaponPools.Count == 0 && mixedPools.Count == 0 && fixedActs.Count == 0 && acts.Count == 0)
        {
            return null;
        }

        return new()
        {
            AvatarCardPoolList = avatarPools.ToImmutable(),
            WeaponCardPoolList = weaponPools.ToImmutable(),
            MixedCardPoolList = mixedPools.ToImmutable(),
            SelectedAvatarCardPoolList = [],
            SelectedMixedCardPoolList = [],
            ActList = acts.ToImmutable(),
            FixedActList = fixedActs.ToImmutable(),
            SelectedActList = [],
        };
    }

    private async ValueTask<ActCalendar?> BuildInternationalActCalendarAsync(HomeCalendarMetadataContext? meta, long nowUnix, CancellationToken token)
    {
        PublicDataParsers.ParsedEnneadCalendar? parsed = await FetchEnneadCalendarAsync(TimeSpan.FromSeconds(10), token).ConfigureAwait(false);
        if (parsed is null)
        {
            return null;
        }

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

            ImmutableArray<CardPoolAvatar> avatars = [.. banner.Characters.Select(c => new CardPoolAvatar
            {
                Id = c.Id,
                Name = ResolveAvatarName(meta, c.Id, c.Name),
                Icon = ResolveAvatarIcon(meta, c.Id, c.Icon),
                Rarity = ToQualityType(c.Rarity),
                Element = ParseElement(c.Element),
                IsInvisible = false,
            })];

            ImmutableArray<CardPoolWeapon> weapons = [.. banner.Weapons.Select(w => new CardPoolWeapon
            {
                Id = w.Id,
                Name = ResolveWeaponName(meta, w.Id, w.Name),
                Icon = ResolveWeaponIcon(meta, w.Id, w.Icon),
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
                PoolStatus = isUpcoming ? CardPoolStatus.Upcoming : CardPoolStatus.Ongoing,
                CountdownSeconds = countdown,
            };

            AddPoolByType(pool, avatarPools, weaponPools, mixedPools);
        }

        ImmutableArray<Act>.Builder acts = ImmutableArray.CreateBuilder<Act>();
        foreach (PublicDataParsers.ParsedEnneadEvent ev in parsed.Events)
        {
            if (ev.EndTime <= nowUnix)
            {
                continue;
            }

            acts.Add(CreateActOther(ev.Id, ev.Name, ev.Description, ev.StartTime, ev.EndTime, nowUnix, BuildLocalizedRewards(ev.Rewards, meta, false)));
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

    private async Task<IReadOnlyList<PublicDataParsers.ParsedAnnCalendarItem>> FetchCnAnnItemsAsync(CancellationToken token)
    {
        string? json = await TryGetStringAsync(CnAnnListPrimaryUrl, TimeSpan.FromSeconds(8), null, token).ConfigureAwait(false)
            ?? await TryGetStringAsync(CnAnnListFallbackUrl, TimeSpan.FromSeconds(8), null, token).ConfigureAwait(false);

        if (json is not null && PublicDataParsers.TryParseOfficialAnnCalendarItems(json, out IReadOnlyList<PublicDataParsers.ParsedAnnCalendarItem> items))
        {
            return items;
        }

        return [];
    }

    private async Task<PublicDataParsers.ParsedEnneadCalendar?> FetchEnneadCalendarAsync(TimeSpan timeout, CancellationToken token)
    {
        string? json = await TryGetStringAsync(EnneadCalendarUrl, timeout, null, token).ConfigureAwait(false);
        if (json is not null && PublicDataParsers.TryParseEnneadCalendar(json, out PublicDataParsers.ParsedEnneadCalendar? parsed))
        {
            return parsed;
        }

        return null;
    }

    private async ValueTask<HomeCalendarMetadataContext?> TryGetMetadataContextAsync(CancellationToken token)
    {
        try
        {
            if (!metadataService.IsInitialized)
            {
                return null;
            }

            return await metadataService.GetContextAsync<HomeCalendarMetadataContext>(token).ConfigureAwait(false);
        }
        catch
        {
            return null;
        }
    }

    private async ValueTask<string?> TryGetStringAsync(string url, TimeSpan timeoutDuration, IReadOnlyDictionary<string, string>? headers, CancellationToken token)
    {
        try
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(timeoutDuration);
            using HttpClient client = httpClientFactory.CreateClient();
            using HttpRequestMessage request = new(HttpMethod.Get, url);
            request.Headers.UserAgent.ParseAdd("Snap.Hutao.Remastered-Archive/1.0.0");
            if (headers is not null)
            {
                foreach ((string k, string v) in headers)
                {
                    request.Headers.TryAddWithoutValidation(k, v);
                }
            }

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

    private static string ResolveChineseBannerName(
        CardPoolType poolType,
        int charIndex,
        ImmutableArray<CardPoolAvatar> avatars,
        ImmutableArray<CardPoolWeapon> weapons,
        IReadOnlyList<PublicDataParsers.ParsedAnnCalendarItem> cnWishes,
        HomeCalendarMetadataContext? meta,
        long nowUnix)
    {
        // 1. Match official CN wish announcement by featured 5★ character/weapon name
        if (poolType is CardPoolType.Avatar)
        {
            foreach (CardPoolAvatar a in avatars)
            {
                if (a.Rarity >= QualityType.QUALITY_ORANGE && !string.IsNullOrWhiteSpace(a.Name))
                {
                    PublicDataParsers.ParsedAnnCalendarItem? matched = cnWishes.FirstOrDefault(w =>
                        !w.IsWeaponWish && !w.IsChronicledWish && w.Title.Contains(a.Name, StringComparison.Ordinal));
                    if (matched is not null)
                    {
                        return matched.Subtitle;
                    }
                }
            }

            List<PublicDataParsers.ParsedAnnCalendarItem> charWishes = [.. cnWishes.Where(static w => !w.IsWeaponWish && !w.IsChronicledWish)];
            if (charIndex < charWishes.Count)
            {
                return charWishes[charIndex].Subtitle;
            }
        }
        else if (poolType is CardPoolType.Weapon)
        {
            PublicDataParsers.ParsedAnnCalendarItem? matched = cnWishes.FirstOrDefault(static w => w.IsWeaponWish);
            if (matched is not null)
            {
                return matched.Subtitle;
            }
        }
        else if (poolType is CardPoolType.Mixed)
        {
            PublicDataParsers.ParsedAnnCalendarItem? matched = cnWishes.FirstOrDefault(static w => w.IsChronicledWish);
            if (matched is not null)
            {
                return matched.Subtitle;
            }
        }

        // 2. Match local Chinese GachaEvent metadata by UP 5★ ID
        if (meta is not null && !meta.GachaEvents.IsDefaultOrEmpty)
        {
            DateTimeOffset nowDto = DateTimeOffset.FromUnixTimeSeconds(nowUnix);
            foreach (GachaEvent g in meta.GachaEvents.Where(e => e.To > nowDto))
            {
                if (poolType is CardPoolType.Avatar && avatars.Any(a => a.Rarity >= QualityType.QUALITY_ORANGE && g.UpOrangeList.Contains(a.Id.Value)))
                {
                    return g.Name;
                }

                if (poolType is CardPoolType.Weapon && g.Type is GachaType.ActivityWeapon)
                {
                    return g.Name;
                }

                if (poolType is CardPoolType.Mixed && g.Type is GachaType.ActivityCity)
                {
                    return g.Name;
                }
            }
        }

        // 3. Guaranteed clean Chinese fallback
        return poolType switch
        {
            CardPoolType.Weapon => "神铸赋形·武器活动祈愿",
            CardPoolType.Mixed => "集录祈愿",
            _ => charIndex == 0 ? "角色活动祈愿" : "角色活动祈愿-2",
        };
    }

    private static CardPool? BuildCardPoolFromMetadata(GachaEvent gacha, HomeCalendarMetadataContext meta, long nowUnix, int poolId)
    {
        ImmutableArray<CardPoolAvatar>.Builder avatars = ImmutableArray.CreateBuilder<CardPoolAvatar>();
        ImmutableArray<CardPoolWeapon>.Builder weapons = ImmutableArray.CreateBuilder<CardPoolWeapon>();

        foreach (uint id in gacha.UpOrangeList.Concat(gacha.UpPurpleList))
        {
            if (meta.IdAvatarMap.TryGetValue(id, out Avatar? av))
            {
                avatars.Add(new CardPoolAvatar
                {
                    Id = av.Id,
                    Name = av.Name,
                    Icon = AvatarIconConverter.IconNameToUri(av.Icon),
                    Rarity = av.Quality,
                    Element = ElementName.None,
                    IsInvisible = false,
                });
            }
            else if (meta.IdWeaponMap.TryGetValue(id, out Weapon? wp))
            {
                weapons.Add(new CardPoolWeapon
                {
                    Id = wp.Id,
                    Name = wp.Name,
                    Icon = EquipIconConverter.IconNameToUri(wp.Icon),
                    Rarity = wp.Quality,
                    WikiUrl = DefaultStrategyUri,
                });
            }
        }

        if (avatars.Count == 0 && weapons.Count == 0)
        {
            return null;
        }

        CardPoolType poolType = gacha.Type switch
        {
            GachaType.ActivityWeapon => CardPoolType.Weapon,
            GachaType.ActivityCity => CardPoolType.Mixed,
            _ => CardPoolType.Avatar,
        };

        long startUnix = gacha.From.ToUnixTimeSeconds();
        long endUnix = gacha.To.ToUnixTimeSeconds();
        bool isUpcoming = startUnix > nowUnix;
        int countdown = (int)Math.Clamp((isUpcoming ? startUnix : endUnix) - nowUnix, 0, int.MaxValue);

        return new()
        {
            PoolId = poolId,
            VersionName = string.IsNullOrWhiteSpace(gacha.Version) ? "原神" : gacha.Version,
            PoolName = gacha.Name,
            PoolType = poolType,
            Avatars = avatars.ToImmutable(),
            Weapons = weapons.ToImmutable(),
            StartTimestamp = startUnix,
            EndTimestamp = endUnix,
            JumpUrl = DefaultStrategyUri,
            PoolStatus = isUpcoming ? CardPoolStatus.Upcoming : CardPoolStatus.Ongoing,
            CountdownSeconds = countdown,
        };
    }

    private static ActOther CreateActOther(int id, string name, string description, long startUnix, long endUnix, long nowUnix, ImmutableArray<ActReward> rewards)
    {
        bool isUpcoming = startUnix > nowUnix;
        int countdown = (int)Math.Clamp((isUpcoming ? startUnix : endUnix) - nowUnix, 0, int.MaxValue);
        return new()
        {
            Id = id,
            Name = name,
            StartTimestamp = startUnix,
            EndTimestamp = endUnix,
            Description = description,
            Strategy = DefaultStrategyUri,
            CountdownSeconds = countdown,
            Status = isUpcoming ? ActStatus.Upcoming : ActStatus.Ongoing,
            RewardList = rewards,
            IsFinished = false,
            OtherActDetail = new(),
        };
    }

    private static ImmutableArray<ActReward> BuildLocalizedRewards(IReadOnlyList<PublicDataParsers.ParsedEnneadReward> rawRewards, HomeCalendarMetadataContext? meta, bool isChinese)
    {
        if (rawRewards.Count == 0)
        {
            return BuildDefaultPrimogemRewards(isChinese);
        }

        ImmutableArray<ActReward>.Builder list = ImmutableArray.CreateBuilder<ActReward>(rawRewards.Count);
        foreach (PublicDataParsers.ParsedEnneadReward r in rawRewards)
        {
            string name = ResolveMaterialName(meta, r.Id, r.Name, isChinese);
            list.Add(new ActReward
            {
                ItemId = r.Id,
                Name = name,
                Icon = ToSafeUri(r.Icon, DefaultPrimogemIconUri),
                WikiUrl = DefaultStrategyUri,
                Number = r.Amount,
                Rarity = ToQualityType(r.Rarity),
                HomePageShow = true,
            });
        }

        return list.ToImmutable();
    }

    private static ImmutableArray<ActReward> BuildDefaultPrimogemRewards(bool isChinese)
    {
        return
        [
            new ActReward
            {
                ItemId = 201U,
                Name = isChinese ? "原石" : "Primogem",
                Icon = DefaultPrimogemIconUri,
                WikiUrl = DefaultStrategyUri,
                Number = 0,
                Rarity = QualityType.QUALITY_ORANGE,
                HomePageShow = true,
            },
        ];
    }

    private static void AddPoolByType(
        CardPool pool,
        ImmutableArray<CardPool>.Builder avatarPools,
        ImmutableArray<CardPool>.Builder weaponPools,
        ImmutableArray<CardPool>.Builder mixedPools)
    {
        switch (pool.PoolType)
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

    private static string ResolveAvatarName(HomeCalendarMetadataContext? meta, uint id, string fallback)
    {
        return meta is not null && meta.IdAvatarMap.TryGetValue(id, out Avatar? av) && !string.IsNullOrWhiteSpace(av.Name)
            ? av.Name
            : fallback;
    }

    private static Uri ResolveAvatarIcon(HomeCalendarMetadataContext? meta, uint id, string fallbackUrl)
    {
        if (Uri.TryCreate(fallbackUrl, UriKind.Absolute, out Uri? uri))
        {
            return uri;
        }

        return meta is not null && meta.IdAvatarMap.TryGetValue(id, out Avatar? av)
            ? AvatarIconConverter.IconNameToUri(av.Icon)
            : StaticResourcesEndpoints.UIIconNone;
    }

    private static string ResolveWeaponName(HomeCalendarMetadataContext? meta, uint id, string fallback)
    {
        return meta is not null && meta.IdWeaponMap.TryGetValue(id, out Weapon? wp) && !string.IsNullOrWhiteSpace(wp.Name)
            ? wp.Name
            : fallback;
    }

    private static Uri ResolveWeaponIcon(HomeCalendarMetadataContext? meta, uint id, string fallbackUrl)
    {
        if (Uri.TryCreate(fallbackUrl, UriKind.Absolute, out Uri? uri))
        {
            return uri;
        }

        return meta is not null && meta.IdWeaponMap.TryGetValue(id, out Weapon? wp)
            ? EquipIconConverter.IconNameToUri(wp.Icon)
            : StaticResourcesEndpoints.UIItemIconNone;
    }

    private static string ResolveMaterialName(HomeCalendarMetadataContext? meta, uint id, string fallback, bool isChinese)
    {
        if (meta is not null && meta.IdMaterialMap.TryGetValue(id, out Material? material) && !string.IsNullOrWhiteSpace(material.Name))
        {
            return material.Name;
        }

        if (isChinese)
        {
            return id switch
            {
                201U => "原石",
                202U => "摩拉",
                104003U => "大英雄的经验",
                104002U => "冒险家的经验",
                104013U => "精锻用魔矿",
                _ => fallback,
            };
        }

        return fallback;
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

    private sealed class HomeCalendarMetadataContext : IMetadataContext,
        IMetadataDictionaryIdAvatarSource,
        IMetadataDictionaryIdWeaponSource,
        IMetadataDictionaryIdMaterialSource,
        IMetadataArrayGachaEventSource
    {
        public ImmutableDictionary<AvatarId, Avatar> IdAvatarMap { get; set; } = default!;

        public ImmutableDictionary<WeaponId, Weapon> IdWeaponMap { get; set; } = default!;

        public ImmutableDictionary<MaterialId, Material> IdMaterialMap { get; set; } = default!;

        public ImmutableArray<GachaEvent> GachaEvents { get; set; } = default!;
    }
}
