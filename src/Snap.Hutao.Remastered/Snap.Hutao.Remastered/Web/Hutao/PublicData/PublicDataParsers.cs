// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Snap.Hutao.Remastered.Web.Hutao.PublicData;

/// <summary>
/// Native-AOT-safe, WinUI-free parsers for public community and official endpoints.
/// Every parser uses <see cref="JsonDocument"/> without reflection serialization.
/// </summary>
public static partial class PublicDataParsers
{
    public sealed record ParsedWallpaper(string Url, string SourceUrl, string Author, string Uploader);

    public sealed record ParsedYsHelperAvatar(
        string Name,
        string EnglishName,
        string AvatarUrl,
        int Star,
        int UseCount,
        int OwnCount,
        double UseRate,
        double OwnRate,
        double[] ConstellationRates);

    public sealed record ParsedYsHelperTeam(
        string[] AvatarUrls,
        int UseCount,
        int UpUseNum,
        int DownUseNum);

    public sealed record ParsedYsHelperAbyss(
        int ScheduleId,
        int? PreviousScheduleId,
        int TotalSamples,
        int ValidSamples,
        double RestartTimesAvg,
        long TimestampMs,
        IReadOnlyList<ParsedYsHelperAvatar> Avatars,
        IReadOnlyList<ParsedYsHelperTeam> Teams,
        IReadOnlyDictionary<string, ParsedYsHelperAvatar> AvatarByUrl);

    public sealed record ParsedRoleAvgEntry(
        string Name,
        string EnglishName,
        int RoleSum,
        IReadOnlyList<(string WeaponName, double Rate)> Weapons,
        IReadOnlyList<(string SetExpression, double Rate)> ArtifactSets);

    public sealed record ParsedReliquarySetPart(string SetName, int Count);

    public sealed record ParsedLelaerGachaBanner(
        string Version,
        string StartTime,
        string EndTime,
        IReadOnlyDictionary<string, uint> ItemCounts);

    public sealed record ParsedLelaerGachaStats(
        ParsedLelaerGachaBanner? RoleBanner,
        ParsedLelaerGachaBanner? WeaponBanner,
        ParsedLelaerGachaBanner? HybridBanner);

    public sealed record ParsedPaimonMoeWishItem(string Slug, string Type, uint Count);

    public sealed record ParsedPaimonMoeWish(
        long TotalValidPulls,
        IReadOnlyList<(int Pull, long Count)> Distribution,
        IReadOnlyList<ParsedPaimonMoeWishItem> Items);

    public sealed record ParsedPaimonMoeBannerIds(
        IReadOnlyList<int> CharacterBannerIds,
        IReadOnlyList<int> WeaponBannerIds,
        IReadOnlyList<int> ChronicledBannerIds);

    public sealed record ParsedYattaAvatar(
        uint Id,
        string Name,
        string Route,
        string Icon,
        int Rank,
        int BirthMonth,
        int BirthDay);

    public sealed record ParsedYattaNamedItem(uint Id, string Name, string Route);

    public sealed record ParsedEnneadBannerItem(uint Id, string Name, string Icon, string Element, int Rarity);

    public sealed record ParsedEnneadBanner(
        int Id,
        string Name,
        string Version,
        long StartTime,
        long EndTime,
        IReadOnlyList<ParsedEnneadBannerItem> Characters,
        IReadOnlyList<ParsedEnneadBannerItem> Weapons);

    public sealed record ParsedEnneadReward(uint Id, string Name, string Icon, int Rarity, int Amount);

    public sealed record ParsedEnneadEvent(
        int Id,
        string Name,
        string Description,
        string TypeName,
        long StartTime,
        long EndTime,
        IReadOnlyList<ParsedEnneadReward> Rewards);

    public sealed record ParsedEnneadCalendar(
        IReadOnlyList<ParsedEnneadBanner> Banners,
        IReadOnlyList<ParsedEnneadEvent> Events);

    public sealed record ParsedSignInAward(string Icon, string Name, int Count);

    public sealed record ParsedSignInHome(int Month, IReadOnlyList<ParsedSignInAward> Awards);

    public sealed record ParsedObcBirthday(
        string Name,
        int BirthMonth,
        int BirthDay,
        string IconUrl,
        long StartUnix);

    public sealed record ParsedAnnCalendarItem(
        int AnnId,
        int TypeId,
        string Subtitle,
        string Title,
        string BannerUrl,
        long StartUnix,
        long EndUnix,
        bool IsWishBanner,
        bool IsWeaponWish,
        bool IsChronicledWish,
        bool IsShopOrMeta);

    [GeneratedRegex(@"总样本\s*(\d+)\s*份")]
    private static partial Regex TotalSamplesRegex();

    [GeneratedRegex(@"^(?<name>.+?)(?<count>[124])$")]
    private static partial Regex ReliquaryPartRegex();

    [GeneratedRegex(@"\b(300\d{3}|400\d{3}|500\d{3})\b")]
    private static partial Regex PaimonBannerIdRegex();

    public static bool TryParseBingWallpaper(string json, out ParsedWallpaper? wallpaper)
    {
        wallpaper = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("images", out JsonElement images) || images.ValueKind != JsonValueKind.Array || images.GetArrayLength() == 0)
            {
                return false;
            }

            JsonElement first = images[0];
            string rawUrl = GetString(first, "url");
            if (string.IsNullOrWhiteSpace(rawUrl))
            {
                return false;
            }

            string fullUrl = rawUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? rawUrl
                : $"https://www.bing.com{rawUrl}";
            string sourceUrl = GetString(first, "copyrightlink");
            if (string.IsNullOrWhiteSpace(sourceUrl) || !sourceUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase))
            {
                sourceUrl = "https://www.bing.com/";
            }

            string author = GetString(first, "copyright");
            if (string.IsNullOrWhiteSpace(author))
            {
                author = "Bing Daily Wallpaper";
            }

            wallpaper = new(fullUrl, sourceUrl, author, "Bing");
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryParseHoYoPlayWallpaper(string json, out ParsedWallpaper? wallpaper)
    {
        wallpaper = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out JsonElement data)
                || !data.TryGetProperty("game_info_list", out JsonElement list)
                || list.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            string? fallbackBgUrl = null;
            string? fallbackSourceUrl = null;

            foreach (JsonElement gameInfo in list.EnumerateArray())
            {
                string biz = string.Empty;
                if (gameInfo.TryGetProperty("game", out JsonElement game) && game.ValueKind == JsonValueKind.Object)
                {
                    biz = GetString(game, "biz");
                }

                if (!gameInfo.TryGetProperty("backgrounds", out JsonElement backgrounds)
                    || backgrounds.ValueKind != JsonValueKind.Array
                    || backgrounds.GetArrayLength() == 0)
                {
                    continue;
                }

                string? candidateUrl = null;
                string? candidateSource = null;
                foreach (JsonElement bg in backgrounds.EnumerateArray())
                {
                    if (bg.TryGetProperty("background", out JsonElement bgObj) && bgObj.ValueKind == JsonValueKind.Object)
                    {
                        string url = GetString(bgObj, "url");
                        if (!string.IsNullOrWhiteSpace(url))
                        {
                            candidateUrl = url;
                            candidateSource = GetString(bgObj, "link");
                            break;
                        }
                    }
                }

                if (string.IsNullOrWhiteSpace(candidateUrl))
                {
                    continue;
                }

                if (biz.StartsWith("hk4e_", StringComparison.OrdinalIgnoreCase))
                {
                    string source = !string.IsNullOrWhiteSpace(candidateSource) && candidateSource.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                        ? candidateSource
                        : "https://ys.mihoyo.com/";
                    wallpaper = new(candidateUrl, source, "HoYoPlay", "HoYoPlay");
                    return true;
                }

                fallbackBgUrl ??= candidateUrl;
                fallbackSourceUrl ??= candidateSource;
            }

            if (!string.IsNullOrWhiteSpace(fallbackBgUrl))
            {
                string source = !string.IsNullOrWhiteSpace(fallbackSourceUrl) && fallbackSourceUrl.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                    ? fallbackSourceUrl
                    : "https://ys.mihoyo.com/";
                wallpaper = new(fallbackBgUrl, source, "HoYoPlay", "HoYoPlay");
                return true;
            }

            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryFindObcContentId(string json, string avatarName, out string? contentId)
    {
        contentId = null;
        if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(avatarName))
        {
            return false;
        }

        string target = NormalizeName(avatarName);
        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out JsonElement data)
                || !data.TryGetProperty("list", out JsonElement channels)
                || channels.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            foreach (JsonElement channel in channels.EnumerateArray())
            {
                if (!channel.TryGetProperty("list", out JsonElement items) || items.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (JsonElement item in items.EnumerateArray())
                {
                    string title = GetString(item, "title");
                    string alias = GetString(item, "alias_name");
                    if (string.Equals(NormalizeName(title), target, StringComparison.OrdinalIgnoreCase)
                        || (!string.IsNullOrWhiteSpace(alias) && string.Equals(NormalizeName(alias), target, StringComparison.OrdinalIgnoreCase)))
                    {
                        int id = GetInt32(item, "content_id");
                        if (id > 0)
                        {
                            contentId = id.ToString(CultureInfo.InvariantCulture);
                            return true;
                        }
                    }
                }
            }

            return false;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryParseYsHelperAbyss(string json, out ParsedYsHelperAbyss? parsed)
    {
        parsed = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            int validSamples = GetInt32(root, "top_own");
            int totalSamples = validSamples;
            string tips = GetString(root, "tips");
            Match totalMatch = TotalSamplesRegex().Match(tips);
            if (totalMatch.Success && int.TryParse(totalMatch.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsedTotal) && parsedTotal > 0)
            {
                totalSamples = parsedTotal;
            }

            double restartAvg = GetDouble(root, "restart_times_avg");
            int scheduleId = GetInt32(root, "now_version");
            int? previousScheduleId = null;

            if (root.TryGetProperty("history_list", out JsonElement historyList) && historyList.ValueKind == JsonValueKind.Array)
            {
                int idx = 0;
                foreach (JsonElement hist in historyList.EnumerateArray())
                {
                    int val = GetInt32(hist, "value");
                    if (idx == 0 && scheduleId <= 0 && val > 0)
                    {
                        scheduleId = val;
                    }
                    else if (idx == 1 && val > 0)
                    {
                        previousScheduleId = val;
                    }

                    idx++;
                }
            }

            long timestampMs = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();
            string lastUpdate = GetString(root, "last_update");
            if (!string.IsNullOrWhiteSpace(lastUpdate)
                && DateTime.TryParseExact(lastUpdate.Trim(), ["yyyy-MM-dd HH:mm", "yyyy-MM-dd HH:mm:ss"], CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime parsedDt))
            {
                DateTimeOffset dto = new(parsedDt, TimeSpan.FromHours(8));
                timestampMs = dto.ToUnixTimeMilliseconds();
            }

            Dictionary<string, ParsedYsHelperAvatar> byKey = new(StringComparer.OrdinalIgnoreCase);
            Dictionary<string, ParsedYsHelperAvatar> byUrl = new(StringComparer.OrdinalIgnoreCase);

            void MergeAvatar(JsonElement elem)
            {
                if (elem.ValueKind != JsonValueKind.Object)
                {
                    return;
                }

                string name = GetString(elem, "name");
                if (string.IsNullOrWhiteSpace(name))
                {
                    return;
                }

                string ename = GetString(elem, "ename");
                string avatarUrl = GetString(elem, "avatar");
                int star = GetInt32(elem, "star");
                int useCount = GetInt32(elem, "use");
                int ownCount = GetInt32(elem, "own");
                double useRate = ClampFraction(GetDouble(elem, "use_rate") / 100.0);
                double ownRate = ClampFraction(GetDouble(elem, "own_rate") / 100.0);

                double[] cRates =
                [
                    ClampFraction(GetDouble(elem, "c0_rate") / 100.0),
                    ClampFraction(GetDouble(elem, "c1_rate") / 100.0),
                    ClampFraction(GetDouble(elem, "c2_rate") / 100.0),
                    ClampFraction(GetDouble(elem, "c3_rate") / 100.0),
                    ClampFraction(GetDouble(elem, "c4_rate") / 100.0),
                    ClampFraction(GetDouble(elem, "c5_rate") / 100.0),
                    ClampFraction(GetDouble(elem, "c6_rate") / 100.0),
                ];

                bool hasConstellations = cRates.Any(static r => r > 0);
                string key = NormalizeName(name);

                if (byKey.TryGetValue(key, out ParsedYsHelperAvatar? existing))
                {
                    ParsedYsHelperAvatar merged = new(
                        name,
                        string.IsNullOrWhiteSpace(existing.EnglishName) ? ename : existing.EnglishName,
                        string.IsNullOrWhiteSpace(existing.AvatarUrl) ? avatarUrl : existing.AvatarUrl,
                        existing.Star > 0 ? existing.Star : star,
                        Math.Max(existing.UseCount, useCount),
                        Math.Max(existing.OwnCount, ownCount),
                        Math.Max(existing.UseRate, useRate),
                        Math.Max(existing.OwnRate, ownRate),
                        hasConstellations ? cRates : existing.ConstellationRates);
                    byKey[key] = merged;
                    if (!string.IsNullOrWhiteSpace(merged.AvatarUrl))
                    {
                        byUrl[merged.AvatarUrl] = merged;
                    }
                }
                else
                {
                    ParsedYsHelperAvatar created = new(name, ename, avatarUrl, star, useCount, ownCount, useRate, ownRate, cRates);
                    byKey[key] = created;
                    if (!string.IsNullOrWhiteSpace(avatarUrl))
                    {
                        byUrl[avatarUrl] = created;
                    }
                }
            }

            if (root.TryGetProperty("has_list", out JsonElement hasList) && hasList.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement elem in hasList.EnumerateArray())
                {
                    MergeAvatar(elem);
                }
            }

            List<ParsedYsHelperTeam> teams = [];
            if (root.TryGetProperty("result", out JsonElement result) && result.ValueKind == JsonValueKind.Array)
            {
                int resLen = result.GetArrayLength();
                if (resLen > 0 && result[0].ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement tierGroup in result[0].EnumerateArray())
                    {
                        if (tierGroup.TryGetProperty("list", out JsonElement tierList) && tierList.ValueKind == JsonValueKind.Array)
                        {
                            foreach (JsonElement elem in tierList.EnumerateArray())
                            {
                                MergeAvatar(elem);
                            }
                        }
                        else
                        {
                            MergeAvatar(tierGroup);
                        }
                    }
                }

                for (int rIdx = 1; rIdx <= 2 && rIdx < resLen; rIdx++)
                {
                    if (result[rIdx].ValueKind == JsonValueKind.Array)
                    {
                        foreach (JsonElement elem in result[rIdx].EnumerateArray())
                        {
                            MergeAvatar(elem);
                        }
                    }
                }

                if (resLen > 3 && result[3].ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement teamElem in result[3].EnumerateArray())
                    {
                        if (!teamElem.TryGetProperty("role", out JsonElement roles) || roles.ValueKind != JsonValueKind.Array)
                        {
                            continue;
                        }

                        List<string> urls = new(4);
                        foreach (JsonElement role in roles.EnumerateArray())
                        {
                            string u = GetString(role, "avatar");
                            if (!string.IsNullOrWhiteSpace(u))
                            {
                                urls.Add(u);
                            }
                        }

                        if (urls.Count == 0)
                        {
                            continue;
                        }

                        int useNum = GetInt32(teamElem, "use");
                        int upNum = GetInt32(teamElem, "up_use_num");
                        int downNum = GetInt32(teamElem, "down_use_num");
                        teams.Add(new([.. urls], useNum, upNum, downNum));
                    }
                }
            }

            if (byKey.Count == 0)
            {
                return false;
            }

            if (validSamples <= 0)
            {
                validSamples = byKey.Values.Max(static a => a.OwnCount);
            }

            if (totalSamples < validSamples)
            {
                totalSamples = validSamples;
            }

            parsed = new(
                scheduleId,
                previousScheduleId,
                totalSamples,
                validSamples,
                restartAvg,
                timestampMs,
                [.. byKey.Values],
                teams,
                byUrl);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryParseLelaerRoleAvg(string json, out IReadOnlyList<ParsedRoleAvgEntry> entries)
    {
        entries = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("result", out JsonElement result) || result.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            List<ParsedRoleAvgEntry> list = [];
            foreach (JsonElement item in result.EnumerateArray())
            {
                string role = GetString(item, "role");
                if (string.IsNullOrWhiteSpace(role))
                {
                    continue;
                }

                string ename = GetString(item, "ename");
                int roleSum = GetInt32(item, "role_sum");

                List<(string, double)> weapons = [];
                if (item.TryGetProperty("weapon", out JsonElement weaponArr) && weaponArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement w in weaponArr.EnumerateArray())
                    {
                        string wName = GetString(w, "name");
                        double wRate = ClampFraction(GetDouble(w, "rate") / 100.0);
                        if (!string.IsNullOrWhiteSpace(wName) && wRate > 0)
                        {
                            weapons.Add((wName, wRate));
                        }
                    }
                }

                List<(string, double)> sets = [];
                if (item.TryGetProperty("artifacts_set", out JsonElement setArr) && setArr.ValueKind == JsonValueKind.Array)
                {
                    foreach (JsonElement s in setArr.EnumerateArray())
                    {
                        string sName = GetString(s, "name");
                        double sRate = ClampFraction(GetDouble(s, "rate") / 100.0);
                        if (!string.IsNullOrWhiteSpace(sName) && sRate > 0)
                        {
                            sets.Add((sName, sRate));
                        }
                    }
                }

                list.Add(new(role, ename, roleSum, weapons, sets));
            }

            entries = list;
            return list.Count > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static IReadOnlyList<ParsedReliquarySetPart> ParseReliquarySetExpression(string expression)
    {
        if (string.IsNullOrWhiteSpace(expression))
        {
            return [];
        }

        string trimmed = expression.Trim();
        if (trimmed.Contains("暂无", StringComparison.Ordinal)
            || trimmed.Contains("散搭", StringComparison.Ordinal)
            || trimmed.Contains("其他", StringComparison.Ordinal)
            || trimmed.Equals("None", StringComparison.OrdinalIgnoreCase))
        {
            return [];
        }

        string[] segments = trimmed.Split(['+', '＋', '/', '、'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        List<ParsedReliquarySetPart> parts = new(segments.Length);
        foreach (string segment in segments)
        {
            Match m = ReliquaryPartRegex().Match(segment);
            if (!m.Success)
            {
                return [];
            }

            string setName = m.Groups["name"].Value.Trim();
            int count = int.Parse(m.Groups["count"].Value, CultureInfo.InvariantCulture);
            if (string.IsNullOrWhiteSpace(setName) || count <= 0)
            {
                return [];
            }

            parts.Add(new(setName, count));
        }

        return parts;
    }

    public static bool TryParseLelaerGachaStats(string json, out ParsedLelaerGachaStats? stats)
    {
        stats = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            ParsedLelaerGachaBanner? role = ParseLelaerBannerFirst(root, "roleList");
            ParsedLelaerGachaBanner? weapon = ParseLelaerBannerFirst(root, "weaponList");
            ParsedLelaerGachaBanner? hybrid = ParseLelaerBannerFirst(root, "hybridList");

            if (role is null && weapon is null && hybrid is null)
            {
                return false;
            }

            stats = new(role, weapon, hybrid);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static ParsedLelaerGachaBanner? ParseLelaerBannerFirst(JsonElement root, string arrayName)
    {
        if (!root.TryGetProperty(arrayName, out JsonElement arr) || arr.ValueKind != JsonValueKind.Array || arr.GetArrayLength() == 0)
        {
            return null;
        }

        JsonElement first = arr[0];
        if (first.ValueKind != JsonValueKind.Object || !first.TryGetProperty("content", out JsonElement content) || content.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        Dictionary<string, uint> counts = new(StringComparer.OrdinalIgnoreCase);
        foreach (JsonProperty prop in content.EnumerateObject())
        {
            long val = GetInt64Value(prop.Value);
            if (val > 0)
            {
                counts[prop.Name] = val > uint.MaxValue ? uint.MaxValue : (uint)val;
            }
        }

        if (counts.Count == 0)
        {
            return null;
        }

        return new(GetString(first, "version"), GetString(first, "start_time"), GetString(first, "end_time"), counts);
    }

    public static bool TryParsePaimonMoeWish(string json, int maxPullThreshold, out ParsedPaimonMoeWish? wish)
    {
        wish = null;
        if (string.IsNullOrWhiteSpace(json) || maxPullThreshold <= 0)
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            List<(int Pull, long Count)> dist = new(maxPullThreshold);
            long totalValid = 0;

            if (root.TryGetProperty("pityCount", out JsonElement pityCount)
                && pityCount.ValueKind == JsonValueKind.Object
                && pityCount.TryGetProperty("legendary", out JsonElement legendary)
                && legendary.ValueKind == JsonValueKind.Array)
            {
                int index = 0;
                foreach (JsonElement elem in legendary.EnumerateArray())
                {
                    if (index >= 1 && index <= maxPullThreshold)
                    {
                        long count = GetInt64Value(elem);
                        if (count > 0)
                        {
                            dist.Add((index, count));
                            totalValid += count;
                        }
                    }

                    index++;
                }
            }

            List<ParsedPaimonMoeWishItem> items = [];
            if (root.TryGetProperty("list", out JsonElement list) && list.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement item in list.EnumerateArray())
                {
                    string slug = GetString(item, "name");
                    string type = GetString(item, "type");
                    long count = GetInt64(item, "count");
                    if (!string.IsNullOrWhiteSpace(slug) && count > 0)
                    {
                        items.Add(new(slug, type, count > uint.MaxValue ? uint.MaxValue : (uint)count));
                    }
                }
            }

            if (dist.Count == 0 && items.Count == 0)
            {
                return false;
            }

            wish = new(totalValid, dist, items);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static ParsedPaimonMoeBannerIds ParsePaimonMoeBannerIds(string bannersJs)
    {
        SortedSet<int> chars = [];
        SortedSet<int> weapons = [];
        SortedSet<int> chronicled = [];

        if (!string.IsNullOrWhiteSpace(bannersJs))
        {
            foreach (Match m in PaimonBannerIdRegex().Matches(bannersJs))
            {
                if (int.TryParse(m.Groups[1].Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int id))
                {
                    if (id is >= 300001 and < 400000)
                    {
                        chars.Add(id);
                    }
                    else if (id is >= 400001 and < 500000)
                    {
                        weapons.Add(id);
                    }
                    else if (id is >= 500001 and < 600000)
                    {
                        chronicled.Add(id);
                    }
                }
            }
        }

        return new(
            [.. chars.Reverse()],
            [.. weapons.Reverse()],
            [.. chronicled.Reverse()]);
    }

    public static bool TryParseYattaAvatars(string json, out IReadOnlyList<ParsedYattaAvatar> avatars)
    {
        avatars = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out JsonElement data)
                || !data.TryGetProperty("items", out JsonElement items)
                || items.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            List<ParsedYattaAvatar> list = [];
            foreach (JsonProperty prop in items.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                uint id = GetUInt32(prop.Value, "id");
                if (id == 0 && !uint.TryParse(prop.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
                {
                    continue;
                }

                string name = GetString(prop.Value, "name");
                string route = GetString(prop.Value, "route");
                string icon = GetString(prop.Value, "icon");
                int rank = GetInt32(prop.Value, "rank");
                int month = 0;
                int day = 0;
                if (prop.Value.TryGetProperty("birthday", out JsonElement bd) && bd.ValueKind == JsonValueKind.Array && bd.GetArrayLength() >= 2)
                {
                    month = GetInt32Value(bd[0]);
                    day = GetInt32Value(bd[1]);
                }

                if (!string.IsNullOrWhiteSpace(name))
                {
                    list.Add(new(id, name, route, icon, rank, month, day));
                }
            }

            avatars = list;
            return list.Count > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryParseYattaNamedItems(string json, out IReadOnlyList<ParsedYattaNamedItem> itemsOut)
    {
        itemsOut = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out JsonElement data)
                || !data.TryGetProperty("items", out JsonElement items)
                || items.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            List<ParsedYattaNamedItem> list = [];
            foreach (JsonProperty prop in items.EnumerateObject())
            {
                if (prop.Value.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                uint id = GetUInt32(prop.Value, "id");
                if (id == 0 && !uint.TryParse(prop.Name, NumberStyles.Integer, CultureInfo.InvariantCulture, out id))
                {
                    continue;
                }

                string name = GetString(prop.Value, "name");
                string route = GetString(prop.Value, "route");
                if (!string.IsNullOrWhiteSpace(name))
                {
                    list.Add(new(id, name, route));
                }
            }

            itemsOut = list;
            return list.Count > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryParseEnneadCalendar(string json, out ParsedEnneadCalendar? calendar)
    {
        calendar = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            JsonElement root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            List<ParsedEnneadBanner> banners = [];
            if (root.TryGetProperty("banners", out JsonElement bannerArr) && bannerArr.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement b in bannerArr.EnumerateArray())
                {
                    int id = GetInt32(b, "id");
                    string name = GetString(b, "name");
                    string version = GetString(b, "version");
                    long start = GetInt64(b, "start_time");
                    long end = GetInt64(b, "end_time");

                    List<ParsedEnneadBannerItem> chars = ParseBannerItems(b, "characters");
                    List<ParsedEnneadBannerItem> weapons = ParseBannerItems(b, "weapons");
                    if (!string.IsNullOrWhiteSpace(name) && end > 0)
                    {
                        banners.Add(new(id, name, version, start, end, chars, weapons));
                    }
                }
            }

            List<ParsedEnneadEvent> events = [];
            ParseEnneadEventArray(root, "challenges", events);
            ParseEnneadEventArray(root, "events", events);

            if (banners.Count == 0 && events.Count == 0)
            {
                return false;
            }

            calendar = new(banners, events);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static List<ParsedEnneadBannerItem> ParseBannerItems(JsonElement parent, string propertyName)
    {
        List<ParsedEnneadBannerItem> list = [];
        if (!parent.TryGetProperty(propertyName, out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return list;
        }

        foreach (JsonElement item in arr.EnumerateArray())
        {
            uint id = GetUInt32(item, "id");
            string name = GetString(item, "name");
            string icon = GetString(item, "icon");
            string element = GetString(item, "element");
            int rarity = GetInt32(item, "rarity");
            if (!string.IsNullOrWhiteSpace(name))
            {
                list.Add(new(id, name, icon, element, rarity));
            }
        }

        return list;
    }

    private static void ParseEnneadEventArray(JsonElement root, string propertyName, List<ParsedEnneadEvent> target)
    {
        if (!root.TryGetProperty(propertyName, out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
        {
            return;
        }

        foreach (JsonElement ev in arr.EnumerateArray())
        {
            int id = GetInt32(ev, "id");
            string name = GetString(ev, "name");
            string description = GetString(ev, "description");
            string typeName = GetString(ev, "type_name");
            long start = GetInt64(ev, "start_time");
            long end = GetInt64(ev, "end_time");

            List<ParsedEnneadReward> rewards = [];
            if (ev.TryGetProperty("special_reward", out JsonElement special) && special.ValueKind == JsonValueKind.Object)
            {
                if (TryParseEnneadReward(special, out ParsedEnneadReward? r) && r is not null)
                {
                    rewards.Add(r);
                }
            }

            if (ev.TryGetProperty("rewards", out JsonElement rewardArr) && rewardArr.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement rElem in rewardArr.EnumerateArray())
                {
                    if (TryParseEnneadReward(rElem, out ParsedEnneadReward? r) && r is not null)
                    {
                        rewards.Add(r);
                    }
                }
            }

            if (!string.IsNullOrWhiteSpace(name) && end > 0)
            {
                target.Add(new(id, name, description, typeName, start, end, rewards));
            }
        }
    }

    private static bool TryParseEnneadReward(JsonElement elem, out ParsedEnneadReward? reward)
    {
        reward = null;
        string icon = GetString(elem, "icon");
        string name = GetString(elem, "name");
        if (string.IsNullOrWhiteSpace(icon) || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        uint id = GetUInt32(elem, "id");
        int rarity = GetInt32(elem, "rarity");
        int amount = GetInt32(elem, "amount");
        reward = new(id, name, icon, rarity <= 0 ? 4 : rarity, amount);
        return true;
    }

    public static bool TryParseHoYoLabSignInHome(string json, out ParsedSignInHome? home)
    {
        home = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out JsonElement data) || data.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            int month = GetInt32(data, "month");
            if (month is < 1 or > 12)
            {
                month = DateTime.Now.Month;
            }

            List<ParsedSignInAward> awards = [];
            if (data.TryGetProperty("awards", out JsonElement arr) && arr.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement a in arr.EnumerateArray())
                {
                    string icon = GetString(a, "icon");
                    string name = GetString(a, "name");
                    int cnt = GetInt32(a, "cnt");
                    if (!string.IsNullOrWhiteSpace(icon) && !string.IsNullOrWhiteSpace(name))
                    {
                        awards.Add(new(icon, name, cnt));
                    }
                }
            }

            if (awards.Count == 0)
            {
                return false;
            }

            home = new(month, awards);
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryParseObcCalendarBirthdays(string json, out IReadOnlyList<ParsedObcBirthday> birthdays)
    {
        birthdays = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out JsonElement data)
                || !data.TryGetProperty("list", out JsonElement list)
                || list.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            Dictionary<string, ParsedObcBirthday> dedup = new(StringComparer.OrdinalIgnoreCase);
            foreach (JsonElement item in list.EnumerateArray())
            {
                string kind = GetString(item, "kind");
                if (!string.Equals(kind, "4", StringComparison.Ordinal))
                {
                    continue;
                }

                string title = GetString(item, "title");
                string name = ExtractObcBirthdayName(title);
                long startUnix = GetInt64(item, "start_time");
                if (string.IsNullOrWhiteSpace(name) || startUnix <= 0)
                {
                    continue;
                }

                DateTimeOffset cst = DateTimeOffset.FromUnixTimeSeconds(startUnix).ToOffset(TimeSpan.FromHours(8));
                string iconUrl = GetString(item, "img_url");
                string key = $"{cst.Month:D2}-{cst.Day:D2}:{NormalizeName(name)}";

                if (!dedup.TryGetValue(key, out ParsedObcBirthday? existing) || startUnix >= existing.StartUnix)
                {
                    string bestIcon = !string.IsNullOrWhiteSpace(iconUrl) ? iconUrl : (existing?.IconUrl ?? string.Empty);
                    dedup[key] = new(name, cst.Month, cst.Day, bestIcon, startUnix);
                }
            }

            birthdays = [.. dedup.Values];
            return dedup.Count > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static string ExtractObcBirthdayName(string? title)
    {
        if (string.IsNullOrWhiteSpace(title))
        {
            return string.Empty;
        }

        string s = title.Trim();
        foreach (string prefix in (string[])["今天是", "今日是"])
        {
            if (s.StartsWith(prefix, StringComparison.Ordinal))
            {
                s = s[prefix.Length..];
                break;
            }
        }

        int bdIdx = s.IndexOf("的生日", StringComparison.Ordinal);
        if (bdIdx > 0)
        {
            s = s[..bdIdx];
        }
        else
        {
            int shortIdx = s.IndexOf("生日", StringComparison.Ordinal);
            if (shortIdx > 0)
            {
                s = s[..shortIdx];
            }
        }

        return s.Trim(' ', '！', '!', '～', '~', '。', '，', ',', '「', '」', '【', '】', '《', '》');
    }

    public static bool TryParseOfficialAnnCalendarItems(string json, out IReadOnlyList<ParsedAnnCalendarItem> items)
    {
        items = [];
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (!doc.RootElement.TryGetProperty("data", out JsonElement data)
                || !data.TryGetProperty("list", out JsonElement groups)
                || groups.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            List<ParsedAnnCalendarItem> result = [];
            foreach (JsonElement group in groups.EnumerateArray())
            {
                int typeId = GetInt32(group, "type_id");
                if (!group.TryGetProperty("list", out JsonElement annList) || annList.ValueKind != JsonValueKind.Array)
                {
                    continue;
                }

                foreach (JsonElement ann in annList.EnumerateArray())
                {
                    int annId = GetInt32(ann, "ann_id");
                    string subtitle = GetString(ann, "subtitle")
                        .Replace("\r<br>", " ", StringComparison.Ordinal)
                        .Replace("<br />", " ", StringComparison.Ordinal)
                        .Replace("<br>", " ", StringComparison.Ordinal)
                        .Trim();
                    string title = GetString(ann, "title").Trim();
                    string banner = GetString(ann, "banner").Trim();
                    long startUnix = ParseCstDateTimeToUnix(GetString(ann, "start_time"));
                    long endUnix = ParseCstDateTimeToUnix(GetString(ann, "end_time"));
                    if (endUnix <= 0 || (string.IsNullOrWhiteSpace(subtitle) && string.IsNullOrWhiteSpace(title)))
                    {
                        continue;
                    }

                    string display = string.IsNullOrWhiteSpace(subtitle) ? title : subtitle;
                    bool isStandardPromo = title.Contains("常驻祈愿", StringComparison.Ordinal) || title.Contains("新手自选", StringComparison.Ordinal);
                    bool isWish = !isStandardPromo && (display.Contains("祈愿", StringComparison.Ordinal) || title.Contains("概率UP", StringComparison.Ordinal));
                    bool isWeaponWish = isWish && (display.Contains("神铸赋形", StringComparison.Ordinal) || title.Contains("神铸赋形", StringComparison.Ordinal) || title.Contains("武器活动祈愿", StringComparison.Ordinal));
                    bool isChronicled = isWish && (display.Contains("集录", StringComparison.Ordinal) || title.Contains("集录", StringComparison.Ordinal));
                    bool isShopOrMeta = display.Contains("礼包", StringComparison.Ordinal)
                        || display.Contains("纪行", StringComparison.Ordinal)
                        || display.Contains("声明", StringComparison.Ordinal)
                        || display.Contains("FAQ", StringComparison.OrdinalIgnoreCase)
                        || display.Contains("防沉迷", StringComparison.Ordinal)
                        || display.Contains("问卷", StringComparison.Ordinal)
                        || display.Contains("调研", StringComparison.Ordinal)
                        || display.Contains("更新说明", StringComparison.Ordinal)
                        || display.Contains("更新内容汇总", StringComparison.Ordinal)
                        || display.Contains("创作者激励", StringComparison.Ordinal)
                        || display.Contains("社区", StringComparison.Ordinal)
                        || display.Contains("每日签到", StringComparison.Ordinal)
                        || display.Contains("纪念站", StringComparison.Ordinal);

                    result.Add(new(annId, typeId, display, title, banner, startUnix, endUnix, isWish, isWeaponWish, isChronicled, isShopOrMeta));
                }
            }

            items = result;
            return result.Count > 0;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static long ParseCstDateTimeToUnix(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return 0;
        }

        if (DateTime.TryParseExact(raw.Trim(), ["yyyy-MM-dd HH:mm:ss", "yyyy-MM-dd HH:mm"], CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt))
        {
            return new DateTimeOffset(dt, TimeSpan.FromHours(8)).ToUnixTimeSeconds();
        }

        return 0;
    }

    public enum DownstreamNoticeSeverity
    {
        Informational = 0,
        Success = 1,
        Warning = 2,
        Error = 3,
    }

    public readonly record struct ParsedDownstreamNotice(
        long Id,
        long UnixTime,
        string Title,
        string Content,
        string Link,
        DownstreamNoticeSeverity Severity = DownstreamNoticeSeverity.Informational,
        string? MinVersion = null,
        string? MaxVersion = null);

    public static bool TryParseGitHubReleaseVersion(string json, out Version? version, out string? htmlUrl)
    {
        version = null;
        htmlUrl = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            string tag = GetString(doc.RootElement, "tag_name");
            htmlUrl = GetString(doc.RootElement, "html_url");
            return TryParseVersionFromTag(tag, out version);
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryParseGitHubLatestVersionForMajor(string json, int expectedMajor, out Version? version, out string? htmlUrl)
    {
        version = null;
        htmlUrl = null;
        if (string.IsNullOrWhiteSpace(json))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Array)
            {
                return false;
            }

            Version? bestVersion = null;
            string? bestUrl = null;
            foreach (JsonElement item in doc.RootElement.EnumerateArray())
            {
                if (item.ValueKind != JsonValueKind.Object)
                {
                    continue;
                }

                if (item.TryGetProperty("draft", out JsonElement draft) && draft.ValueKind == JsonValueKind.True)
                {
                    continue;
                }

                if (item.TryGetProperty("prerelease", out JsonElement prerelease) && prerelease.ValueKind == JsonValueKind.True)
                {
                    continue;
                }

                string tag = GetString(item, "tag_name");
                if (TryParseVersionFromTag(tag, out Version? parsed)
                    && parsed is not null
                    && parsed.Major == expectedMajor
                    && (bestVersion is null || parsed > bestVersion))
                {
                    bestVersion = parsed;
                    bestUrl = GetString(item, "html_url");
                }
            }

            version = bestVersion;
            htmlUrl = bestUrl;
            return bestVersion is not null;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    public static bool TryParseGitHubAtomLatestVersionForMajor(string xmlOrText, int expectedMajor, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(xmlOrText))
        {
            return false;
        }

        Version? bestVersion = null;
        foreach (Match match in Regex.Matches(xmlOrText, @"/releases/tag/v?(\d+\.\d+\.\d+(?:\.\d+)?)", RegexOptions.IgnoreCase))
        {
            if (Version.TryParse(match.Groups[1].Value, out Version? parsed)
                && parsed.Major == expectedMajor
                && (bestVersion is null || parsed > bestVersion))
            {
                bestVersion = parsed;
            }
        }

        version = bestVersion;
        return bestVersion is not null;
    }

    public static bool TryParseDownstreamNotice(string json, string channel, out ParsedDownstreamNotice notice)
    {
        notice = default;
        if (TryParseDownstreamNotices(json, channel, currentVersion: null, out IReadOnlyList<ParsedDownstreamNotice> notices)
            && notices.Count > 0)
        {
            notice = notices[0];
            return true;
        }

        return false;
    }

    public static bool TryParseDownstreamNotices(
        string json,
        string channel,
        Version? currentVersion,
        out IReadOnlyList<ParsedDownstreamNotice> notices)
    {
        return TryParseDownstreamNotices(json, channel, currentVersion, DateTimeOffset.UtcNow, out notices);
    }

    public static bool TryParseDownstreamNotices(
        string json,
        string channel,
        Version? currentVersion,
        DateTimeOffset nowUtc,
        out IReadOnlyList<ParsedDownstreamNotice> notices)
    {
        notices = [];
        if (string.IsNullOrWhiteSpace(json) || string.IsNullOrWhiteSpace(channel))
        {
            return false;
        }

        try
        {
            using JsonDocument doc = JsonDocument.Parse(json);
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                return false;
            }

            // Support schemaVersion 2 flat "notices": [...] array (enabled/scope/severity/minVersion/maxVersion/startTime/endTime/expiresAt)
            if (doc.RootElement.TryGetProperty("notices", out JsonElement flatArray) && flatArray.ValueKind == JsonValueKind.Array)
            {
                List<ParsedDownstreamNotice> v2Collected = [];
                HashSet<long> v2Seen = [];
                foreach (JsonElement item in flatArray.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object)
                    {
                        continue;
                    }

                    if (item.TryGetProperty("enabled", out JsonElement enabledEl) && enabledEl.ValueKind == JsonValueKind.False)
                    {
                        continue;
                    }

                    string scope = GetString(item, "scope");
                    if (!string.IsNullOrWhiteSpace(scope)
                        && !string.Equals(scope, "all", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(scope, "global", StringComparison.OrdinalIgnoreCase)
                        && !string.Equals(scope, "*", StringComparison.Ordinal)
                        && !string.Equals(scope, channel, StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }

                    if (TryGetNoticeTimestamp(item, "startTime", out DateTimeOffset startTime) && nowUtc < startTime)
                    {
                        continue;
                    }

                    if ((TryGetNoticeTimestamp(item, "endTime", out DateTimeOffset endTime)
                            || TryGetNoticeTimestamp(item, "expiresAt", out endTime))
                        && nowUtc > endTime)
                    {
                        continue;
                    }

                    if (TryParseSingleNoticeObject(item, out ParsedDownstreamNotice parsed)
                        && MatchesNoticeVersionRange(currentVersion, parsed.MinVersion, parsed.MaxVersion)
                        && v2Seen.Add(parsed.Id))
                    {
                        v2Collected.Add(parsed);
                    }
                }

                notices = v2Collected;
                return true;
            }

            List<ParsedDownstreamNotice> collected = [];
            HashSet<long> seenIds = [];
            bool matchedAnySection = false;

            if (doc.RootElement.TryGetProperty(channel, out JsonElement channelElement))
            {
                if (TryCollectChannelNotices(channelElement, currentVersion, collected, seenIds))
                {
                    matchedAnySection = true;
                }
            }

            if (!string.Equals(channel, "all", StringComparison.OrdinalIgnoreCase)
                && doc.RootElement.TryGetProperty("all", out JsonElement globalElement))
            {
                if (TryCollectChannelNotices(globalElement, currentVersion, collected, seenIds))
                {
                    matchedAnySection = true;
                }
            }

            if (!matchedAnySection)
            {
                return false;
            }

            notices = collected;
            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static bool TryCollectChannelNotices(
        JsonElement section,
        Version? currentVersion,
        List<ParsedDownstreamNotice> output,
        HashSet<long> seenIds)
    {
        if (section.ValueKind == JsonValueKind.Array)
        {
            bool anyValid = false;
            foreach (JsonElement item in section.EnumerateArray())
            {
                if (TryParseSingleNoticeObject(item, out ParsedDownstreamNotice parsed))
                {
                    anyValid = true;
                    if (MatchesNoticeVersionRange(currentVersion, parsed.MinVersion, parsed.MaxVersion) && seenIds.Add(parsed.Id))
                    {
                        output.Add(parsed);
                    }
                }
            }

            return anyValid || section.GetArrayLength() == 0;
        }

        if (section.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        if (section.TryGetProperty("items", out JsonElement items) && items.ValueKind == JsonValueKind.Array)
        {
            bool anyValid = false;
            foreach (JsonElement item in items.EnumerateArray())
            {
                if (TryParseSingleNoticeObject(item, out ParsedDownstreamNotice parsed))
                {
                    anyValid = true;
                    if (MatchesNoticeVersionRange(currentVersion, parsed.MinVersion, parsed.MaxVersion) && seenIds.Add(parsed.Id))
                    {
                        output.Add(parsed);
                    }
                }
            }

            if (anyValid || items.GetArrayLength() == 0)
            {
                return true;
            }
        }

        if (TryParseSingleNoticeObject(section, out ParsedDownstreamNotice single))
        {
            if (MatchesNoticeVersionRange(currentVersion, single.MinVersion, single.MaxVersion) && seenIds.Add(single.Id))
            {
                output.Add(single);
            }

            return true;
        }

        return false;
    }

    private static bool TryParseSingleNoticeObject(JsonElement entry, out ParsedDownstreamNotice notice)
    {
        notice = default;
        if (entry.ValueKind != JsonValueKind.Object)
        {
            return false;
        }

        long id = GetInt64(entry, "id");
        long unixTime = GetInt64(entry, "unixTime");
        string title = GetString(entry, "title");
        string content = GetString(entry, "content");
        string link = GetString(entry, "link");

        if (id <= 0 || string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(content))
        {
            return false;
        }

        DownstreamNoticeSeverity severity = ParseNoticeSeverity(entry);
        string? minVersion = GetOptionalTrimmedString(entry, "minVersion");
        string? maxVersion = GetOptionalTrimmedString(entry, "maxVersion");

        notice = new ParsedDownstreamNotice(id, unixTime, title, content, link, severity, minVersion, maxVersion);
        return true;
    }

    private static DownstreamNoticeSeverity ParseNoticeSeverity(JsonElement entry)
    {
        if (!entry.TryGetProperty("severity", out JsonElement prop))
        {
            return DownstreamNoticeSeverity.Informational;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out int num))
        {
            return num switch
            {
                1 => DownstreamNoticeSeverity.Success,
                2 => DownstreamNoticeSeverity.Warning,
                3 => DownstreamNoticeSeverity.Error,
                _ => DownstreamNoticeSeverity.Informational,
            };
        }

        if (prop.ValueKind == JsonValueKind.String)
        {
            string? raw = prop.GetString()?.Trim();
            if (string.IsNullOrEmpty(raw))
            {
                return DownstreamNoticeSeverity.Informational;
            }

            if (raw.Equals("success", StringComparison.OrdinalIgnoreCase))
            {
                return DownstreamNoticeSeverity.Success;
            }

            if (raw.Equals("warning", StringComparison.OrdinalIgnoreCase)
                || raw.Equals("warn", StringComparison.OrdinalIgnoreCase))
            {
                return DownstreamNoticeSeverity.Warning;
            }

            if (raw.Equals("error", StringComparison.OrdinalIgnoreCase)
                || raw.Equals("critical", StringComparison.OrdinalIgnoreCase))
            {
                return DownstreamNoticeSeverity.Error;
            }
        }

        return DownstreamNoticeSeverity.Informational;
    }

    private static bool TryGetNoticeTimestamp(JsonElement obj, string name, out DateTimeOffset timestamp)
    {
        timestamp = default;
        if (!obj.TryGetProperty(name, out JsonElement prop) || prop.ValueKind is JsonValueKind.Null or JsonValueKind.Undefined)
        {
            return false;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt64(out long unixNum))
        {
            if (unixNum > 0)
            {
                timestamp = DateTimeOffset.FromUnixTimeSeconds(unixNum);
                return true;
            }

            return false;
        }

        if (prop.ValueKind == JsonValueKind.String)
        {
            string? raw = prop.GetString()?.Trim();
            if (string.IsNullOrWhiteSpace(raw))
            {
                return false;
            }

            if (long.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out long unixStr) && unixStr > 0)
            {
                timestamp = DateTimeOffset.FromUnixTimeSeconds(unixStr);
                return true;
            }

            if (DateTimeOffset.TryParse(raw, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset dto))
            {
                timestamp = dto.ToUniversalTime();
                return true;
            }
        }

        return false;
    }

    private static string? GetOptionalTrimmedString(JsonElement obj, string name)
    {
        string value = GetString(obj, name).Trim();
        return value.Length > 0 ? value : null;
    }

    private static bool MatchesNoticeVersionRange(Version? currentVersion, string? minVersionRaw, string? maxVersionRaw)
    {
        if (currentVersion is null)
        {
            return true;
        }

        if (!string.IsNullOrWhiteSpace(minVersionRaw)
            && TryParseVersionFromTag(minVersionRaw, out Version? minVersion)
            && minVersion is not null
            && CompareVersionAgainstBound(currentVersion, minVersion) < 0)
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(maxVersionRaw)
            && TryParseVersionFromTag(maxVersionRaw, out Version? maxVersion)
            && maxVersion is not null
            && CompareVersionAgainstBound(currentVersion, maxVersion) > 0)
        {
            return false;
        }

        return true;
    }

    private static int CompareVersionAgainstBound(Version current, Version bound)
    {
        int cmp = current.Major.CompareTo(bound.Major);
        if (cmp != 0)
        {
            return cmp;
        }

        cmp = current.Minor.CompareTo(bound.Minor);
        if (cmp != 0)
        {
            return cmp;
        }

        if (bound.Build >= 0)
        {
            int currentBuild = current.Build >= 0 ? current.Build : 0;
            cmp = currentBuild.CompareTo(bound.Build);
            if (cmp != 0)
            {
                return cmp;
            }
        }

        if (bound.Revision >= 0)
        {
            int currentRevision = current.Revision >= 0 ? current.Revision : 0;
            cmp = currentRevision.CompareTo(bound.Revision);
            if (cmp != 0)
            {
                return cmp;
            }
        }

        return 0;
    }

    public static bool TryParseVersionFromTag(string? tag, out Version? version)
    {
        version = null;
        if (string.IsNullOrWhiteSpace(tag))
        {
            return false;
        }

        string cleaned = tag.Trim();
        if (cleaned.StartsWith('v') || cleaned.StartsWith('V'))
        {
            cleaned = cleaned[1..];
        }

        int dash = cleaned.IndexOf('-');
        if (dash > 0)
        {
            cleaned = cleaned[..dash];
        }

        return Version.TryParse(cleaned, out version);
    }

    public static string NormalizeName(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return string.Empty;
        }

        Span<char> buffer = value.Length <= 256 ? stackalloc char[value.Length] : new char[value.Length];
        int len = 0;
        foreach (char c in value)
        {
            if (char.IsWhiteSpace(c) || c is '_' or '-' or '·' or '・' or '\'' or '’' or '"' or ':' or '：' or '.' or ',' or '!' or '！' or '（' or '）' or '(' or ')')
            {
                continue;
            }

            buffer[len++] = char.ToLowerInvariant(c);
        }

        return new(buffer[..len]);
    }

    public static string? ExtractAvatarIconKey(string? avatarUrl)
    {
        if (string.IsNullOrWhiteSpace(avatarUrl))
        {
            return null;
        }

        int idx = avatarUrl.IndexOf("UI_AvatarIcon_", StringComparison.OrdinalIgnoreCase);
        if (idx < 0)
        {
            return null;
        }

        string sub = avatarUrl[idx..];
        int dot = sub.IndexOf('.');
        if (dot > 0)
        {
            sub = sub[..dot];
        }

        int q = sub.IndexOf('?');
        if (q > 0)
        {
            sub = sub[..q];
        }

        return sub;
    }

    private static double ClampFraction(double value)
    {
        if (double.IsNaN(value) || double.IsInfinity(value) || value < 0)
        {
            return 0;
        }

        return value > 1.0 ? 1.0 : value;
    }

    private static string GetString(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out JsonElement prop))
        {
            return string.Empty;
        }

        return prop.ValueKind switch
        {
            JsonValueKind.String => prop.GetString() ?? string.Empty,
            JsonValueKind.Number => prop.GetRawText(),
            _ => string.Empty,
        };
    }

    private static int GetInt32(JsonElement obj, string name)
    {
        return obj.TryGetProperty(name, out JsonElement prop) ? GetInt32Value(prop) : 0;
    }

    private static int GetInt32Value(JsonElement prop)
    {
        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt32(out int num))
        {
            return num;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out double d))
        {
            return (int)Math.Round(d);
        }

        if (prop.ValueKind == JsonValueKind.String
            && int.TryParse(prop.GetString()?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
        {
            return parsed;
        }

        return 0;
    }

    private static uint GetUInt32(JsonElement obj, string name)
    {
        long v = GetInt64(obj, name);
        return v is > 0 and <= uint.MaxValue ? (uint)v : 0;
    }

    private static long GetInt64(JsonElement obj, string name)
    {
        return obj.TryGetProperty(name, out JsonElement prop) ? GetInt64Value(prop) : 0;
    }

    private static long GetInt64Value(JsonElement prop)
    {
        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetInt64(out long num))
        {
            return num;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out double d))
        {
            return (long)Math.Round(d);
        }

        if (prop.ValueKind == JsonValueKind.String
            && long.TryParse(prop.GetString()?.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long parsed))
        {
            return parsed;
        }

        return 0;
    }

    private static double GetDouble(JsonElement obj, string name)
    {
        if (!obj.TryGetProperty(name, out JsonElement prop))
        {
            return 0;
        }

        if (prop.ValueKind == JsonValueKind.Number && prop.TryGetDouble(out double d))
        {
            return d;
        }

        if (prop.ValueKind == JsonValueKind.String)
        {
            string? raw = prop.GetString()?.Trim().TrimEnd('%');
            if (double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out double parsed))
            {
                return parsed;
            }
        }

        return 0;
    }
}
