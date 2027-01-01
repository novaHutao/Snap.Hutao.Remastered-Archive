// Licensed under the MIT license.

using Snap.Hutao.Remastered.Web.Hutao.GachaLog;
using Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using static Snap.Hutao.Remastered.Service.Calendar.PublicCalendarData;

namespace Snap.Hutao.Remastered.Service.Hutao;

internal enum StatisticsProvider
{
    None,
    Kirara,
    Extended,
    Paimon,
}

internal sealed record PublicReport<T>(T? Data, bool Cached = false, StatisticsProvider Provider = StatisticsProvider.None) where T : class;
internal sealed record FloorRates(int Floor, Dictionary<uint, double> Rates);
internal sealed record Ownership(double Rate, double[] Constellations);
internal sealed record Lineup(uint[] Members, int Count);
internal sealed record FloorTeams(int Floor, List<Lineup> First, List<Lineup> Second);
internal sealed record TheaterSample(int Schedule, int Records, long Timestamp, Dictionary<uint, double> Rates);
internal sealed record AbyssSample(Overview Summary, List<FloorRates> Usage, List<FloorRates> Appearance,
    Dictionary<uint, Ownership> Owners, List<FloorTeams> Teams, bool Partial);

// Schedule numbers and denominators belong to the provider. Its aggregation window
// starts at 04:00 UTC+8 on the 16th (Abyss) or the 1st (Theater), independent of PC time.
internal static class PublicStatistics
{
    internal static int Season(DateTimeOffset instant, bool theater = false)
    {
        DateTimeOffset date = instant.ToOffset(TimeSpan.FromHours(8)).AddHours(-4);
        int months = ((date.Year - 2024) * 12) + date.Month - 7;
        return theater ? 3 + months : 97 + months - (date.Day < 16 ? 1 : 0);
    }

    internal static JsonElement Payload(JsonElement root)
    {
        // HTTP 200 can still represent an error (including login required).
        return Number(root, "retcode") == 0 && (!root.TryGetProperty("code", out _) || Number(root, "code") == 0)
            ? Property(root, "data") : default;
    }

    internal static Overview? ReadSummary(JsonElement data, int expected, DateTimeOffset now)
    {
        long records = Number(data, "RecordTotal");
        long total = Number(data, "SpiralAbyssTotal");
        long passed = Number(data, "SpiralAbyssPassed");
        long stars = Number(data, "SpiralAbyssStarTotal");
        long full = Number(data, "SpiralAbyssFullStar");
        long battles = Number(data, "SpiralAbyssBattleTotal");
        long timestamp = Number(data, "Timestamp");
        if (Number(data, "ScheduleId") != expected || records is < 0 or > int.MaxValue ||
            total < 0 || total > records || passed < 0 || passed > total || full < 0 || full > passed ||
            stars is < 0 or > int.MaxValue || stars > 36 * total || battles < 0 ||
            !ValidTimestamp(timestamp, now, total))
        {
            return null;
        }

        return new()
        {
            ScheduleId = expected,
            RecordTotal = (int)records,
            SpiralAbyssTotal = (int)total,
            SpiralAbyssPassed = (int)passed,
            SpiralAbyssFullStar = (int)full,
            SpiralAbyssStarTotal = (int)stars,
            SpiralAbyssBattleTotal = battles,
            Timestamp = timestamp,
        };
    }

    internal static AbyssSample? ReadAbyss(JsonElement root, int expected, DateTimeOffset now)
    {
        Overview? overview = ReadSummary(Property(root, "summary"), expected, now);
        if (overview is null)
        {
            return null;
        }

        if (overview.SpiralAbyssTotal == 0)
        {
            return new(overview, [], [], [], [], false);
        }

        List<FloorRates> usage = ReadFloors(root, "usage");
        List<FloorRates> appearance = ReadFloors(root, "appearance");
        Dictionary<uint, Ownership> owners = [];
        foreach (JsonElement row in Array(root, "holding").Take(512))
        {
            long id = Number(row, "AvatarId");
            if (!IsAvatar(id) || !TryRate(row, "HoldingRate", out double rate))
            {
                continue;
            }

            // The grid binds C0 through C6 by index, not by response order.
            double[] levels = new double[7];
            int seen = 0;
            foreach (JsonElement item in Array(row, "Constellations").Take(8))
            {
                long level = Number(item, "Item");
                if (level is < 0 or > 6 || (seen & (1 << (int)level)) != 0 || !TryRate(item, "Rate", out double value))
                {
                    seen = -1;
                    break;
                }

                levels[level] = value;
                seen |= 1 << (int)level;
            }

            if (seen == 127)
            {
                owners.TryAdd((uint)id, new(rate, levels));
            }
        }

        List<FloorTeams> teams = [];
        foreach (JsonElement row in Array(root, "teams").Take(8))
        {
            long floor = Number(row, "Floor");
            if (floor is < 9 or > 12 || teams.Any(t => t.Floor == floor))
            {
                continue;
            }

            List<Lineup> first = ReadTeams(row, "Up");
            List<Lineup> second = ReadTeams(row, "Down");
            if (first.Count + second.Count > 0)
            {
                teams.Add(new((int)floor, first, second));
            }
        }

        // A positive summary with no usable rows for a metric should trigger
        // a fallback just like a failed subrequest. An empty individual floor is valid.
        bool partial = usage.Count == 0 || appearance.Count == 0 || owners.Count == 0 || teams.Count == 0;
        return new(overview, usage, appearance, owners, teams, partial);
    }

    internal static TheaterSample? ReadTheater(JsonElement data, int expected, DateTimeOffset now)
    {
        long count = Number(data, "RecordTotal");
        long timestamp = Number(data, "Timestamp");
        if (Number(data, "ScheduleId") != expected || count is < 0 or > int.MaxValue ||
            !ValidTimestamp(timestamp, now, count) || Property(data, "BackupAvatarRates").ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        return new(expected, (int)count, timestamp, count == 0 ? [] : ReadRates(data, "BackupAvatarRates"));
    }

    internal static GachaEventStatistics? ReadWishes(JsonElement data)
    {
        if (Number(data, "Status") != 0 || Number(data, "PullsEnumerated") is < 0 or > int.MaxValue)
        {
            return null;
        }

        List<ItemCount>? Pool(string name)
        {
            JsonElement pool = Property(data, name);
            if (pool.ValueKind != JsonValueKind.Array || pool.GetArrayLength() > 1024)
            {
                return null;
            }

            List<ItemCount> rows = [];
            HashSet<uint> seen = [];
            foreach (JsonElement row in pool.EnumerateArray())
            {
                long id = Number(row, "Item");
                long count = Number(row, "Count");
                if ((!IsAvatar(id) && id is not (>= 10000 and <= 99999)) || count is <= 0 or > int.MaxValue || !seen.Add((uint)id))
                {
                    return null;
                }

                rows.Add(new() { Item = (uint)id, Count = (uint)count });
            }

            return rows;
        }

        if (Pool("AvatarEvent") is not { } first || Pool("AvatarEvent2") is not { } second ||
            Pool("WeaponEvent") is not { } weapons || Pool("Chronicled") is not { } chronicled)
        {
            return null;
        }

        long total = first.Concat(second).Concat(weapons).Concat(chronicled).Sum(item => (long)item.Count);
        if (total > int.MaxValue || total > Number(data, "PullsEnumerated"))
        {
            return null;
        }

        return new() { AvatarEvent = first, AvatarEvent2 = second, WeaponEvent = weapons, Chronicled = chronicled };
    }

    internal static long PullCount(GachaEventStatistics sample) =>
        sample.AvatarEvent.Concat(sample.AvatarEvent2).Concat(sample.WeaponEvent).Concat(sample.Chronicled)
            .Sum(item => (long)item.Count);

    internal static Dictionary<uint, double> ReadRates(JsonElement row, string key, bool weapons = false)
    {
        Dictionary<uint, double> values = [];
        foreach (JsonElement pair in Array(row, key).Take(512))
        {
            long id = Number(pair, "Item");
            if ((weapons ? id is >= 10000 and <= 99999 : IsAvatar(id)) && TryRate(pair, "Rate", out double rate))
            {
                values.TryAdd((uint)id, rate);
            }
        }

        return values;
    }

    private static List<FloorRates> ReadFloors(JsonElement root, string key)
    {
        List<FloorRates> rows = [];
        foreach (JsonElement row in Array(root, key).Take(8))
        {
            long floor = Number(row, "Floor");
            if (floor is >= 9 and <= 12 && !rows.Any(t => t.Floor == floor) && ReadRates(row, "Ranks") is { Count: > 0 } values)
            {
                rows.Add(new((int)floor, values));
            }
        }

        return rows;
    }

    private static List<Lineup> ReadTeams(JsonElement row, string side)
    {
        List<Lineup> lineups = [];
        foreach (JsonElement pair in Array(row, side).Take(128))
        {
            // Team Rate is a number of battles, unlike the 0–1 character metrics.
            long count = Number(pair, "Rate");
            string[] parts = Text(pair, "Item", 35).Split(',');
            if (count is <= 0 or > int.MaxValue || parts.Length is < 1 or > 4)
            {
                continue;
            }

            List<uint> ids = [];
            foreach (string part in parts)
            {
                if (uint.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out uint id) && IsAvatar(id) && !ids.Contains(id))
                {
                    ids.Add(id);
                }
            }

            if (ids.Count == parts.Length)
            {
                lineups.Add(new([.. ids], (int)count));
            }
        }

        return [.. lineups.OrderByDescending(team => team.Count)];
    }

    private static bool IsAvatar(long id) => id is >= 10000000 and <= 19999999;

    private static bool ValidTimestamp(long timestamp, DateTimeOffset now, long count) =>
        (count == 0 && timestamp == 0) || (timestamp > 1_600_000_000_000 && timestamp <= now.AddMinutes(10).ToUnixTimeMilliseconds());

    private static bool TryRate(JsonElement item, string name, out double value)
    {
        JsonElement field = Property(item, name);
        value = 0;
        return field.ValueKind == JsonValueKind.Number && field.TryGetDouble(out value) && value is >= 0 and <= 1;
    }
}
