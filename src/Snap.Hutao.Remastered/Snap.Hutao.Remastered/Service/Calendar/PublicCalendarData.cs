// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Snap.Hutao.Remastered.Service.Calendar;

internal sealed record PublicBirthday(uint Id, string Name, int Month, int Day, int Rank);

internal sealed record PublicReward(uint Id, string Name, int Rank, int Amount);

internal sealed record PublicActivity(string Name, string Version, long Start, long End, bool IsWish, List<PublicReward> Items)
{
    public bool IsScheduled => Start > 0;

    public bool IsVisible(long now, bool includePreviews) => IsScheduled ? now < End : includePreviews;
}

// Only these calendar fields cross the boundary. Ignore remote HTML, descriptions,
// links and image URLs. Both server responses and cached responses use this parser.
internal static class PublicCalendarData
{
    public static List<PublicActivity> ReadSchedule(JsonElement root, long now)
    {
        List<PublicActivity> result = [];
        HashSet<(string Group, long Id, string Name)> seen = [];
        foreach (string group in new[] { "banners", "events", "challenges" })
        {
            bool wish = group == "banners";
            foreach (JsonElement entry in Array(root, group).Take(48))
            {
                string name = Text(entry, "name");
                long id = Number(entry, "id");
                long start = Number(entry, "start_time");
                long end = Number(entry, "end_time");
                // Unscheduled events have two explicit zero timestamps. Different
                // challenges may share ID zero. Never infer dates from announcements.
                bool preview = !wish && start == 0 && end == 0;
                if (name.Length == 0 || id < 0 ||
                    (!preview && (start <= 0 || end <= start || end <= now || end - start > 366 * 86400L || end > now + 366 * 86400L)) ||
                    !seen.Add((group, id, name)))
                {
                    continue;
                }

                List<PublicReward> items = [];
                if (wish)
                {
                    ReadItems(entry, "characters", items);
                    ReadItems(entry, "weapons", items);
                }
                else
                {
                    ReadItems(entry, "rewards", items);
                }

                result.Add(new(name, Text(entry, "version", 12), start, end, wish, items));
            }
        }

        return result.OrderBy(a => !a.IsScheduled).ThenBy(a => a.Start > now).ThenBy(a => a.Start > now ? a.Start : a.End).ToList();
    }

    public static List<PublicBirthday> ReadBirthdays(JsonElement root, long now)
    {
        List<PublicBirthday> result = [];
        JsonElement items = Property(Property(root, "data"), "items");
        if (items.ValueKind != JsonValueKind.Object)
        {
            return result;
        }

        HashSet<uint> seen = [];
        foreach (JsonProperty pair in items.EnumerateObject().Take(1024))
        {
            JsonElement entry = pair.Value;
            if (!uint.TryParse(pair.Name, NumberStyles.None, CultureInfo.InvariantCulture, out uint id) ||
                id is < 10000000 or >= 11000000 or 10000005 or 10000007 || Number(entry, "id") != id)
            {
                continue;
            }

            string name = Text(entry, "name");
            long release = Number(entry, "release");
            JsonElement birthday = Property(entry, "birthday");
            if (name.Length == 0 || release <= 0 || release > now ||
                birthday.ValueKind != JsonValueKind.Array || birthday.GetArrayLength() != 2 ||
                birthday[0].ValueKind != JsonValueKind.Number || !birthday[0].TryGetInt32(out int month) ||
                birthday[1].ValueKind != JsonValueKind.Number || !birthday[1].TryGetInt32(out int day) ||
                month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(2000, month) || !seen.Add(id))
            {
                continue;
            }

            result.Add(new(id, name, month, day, Rank(entry, "rank")));
        }

        return result;
    }

    // An incomplete public roster must not drop a local character. A corrected
    // birthday overrides the old date by avatar ID, even across a week boundary.
    public static List<PublicBirthday> MergeBirthdays(IEnumerable<PublicBirthday> local, IEnumerable<PublicBirthday> online)
    {
        return online.Concat(local).DistinctBy(b => b.Id).OrderBy(b => b.Id).ToList();
    }

    public static DateTimeOffset ServerDate(DateTimeOffset now, TimeSpan serverOffset)
    {
        return new DateTimeOffset(now.ToOffset(serverOffset).Date, serverOffset);
    }

    private static void ReadItems(JsonElement entry, string key, List<PublicReward> items)
    {
        foreach (JsonElement item in Array(entry, key).Take(16))
        {
            long id = Number(item, "id");
            long amount = Number(item, "amount");
            string name = Text(item, "name");
            if (id is > 0 and <= uint.MaxValue && name.Length > 0)
            {
                items.Add(new((uint)id, name, Rank(item, "rarity"), amount is > 0 and <= int.MaxValue ? (int)amount : 0));
            }
        }
    }

    private static int Rank(JsonElement entry, string key)
    {
        long rank = Number(entry, key);
        return rank is >= 1 and <= 5 ? (int)rank : 0;
    }

    internal static JsonElement Property(JsonElement entry, string key)
    {
        return entry.ValueKind == JsonValueKind.Object && entry.TryGetProperty(key, out JsonElement value) ? value : default;
    }

    internal static IEnumerable<JsonElement> Array(JsonElement entry, string key)
    {
        JsonElement elements = Property(entry, key);
        return elements.ValueKind == JsonValueKind.Array ? elements.EnumerateArray() : [];
    }

    internal static long Number(JsonElement entry, string key)
    {
        JsonElement value = Property(entry, key);
        return value.ValueKind switch
        {
            JsonValueKind.Number when value.TryGetInt64(out long number) => number,
            JsonValueKind.String when long.TryParse(value.GetString(), NumberStyles.None, CultureInfo.InvariantCulture, out long number) => number,
            _ => -1,
        };
    }

    internal static string Text(JsonElement entry, string key, int limit = 96)
    {
        JsonElement value = Property(entry, key);
        string? text = value.ValueKind == JsonValueKind.String ? value.GetString()?.Trim() : null;
        return !string.IsNullOrEmpty(text) && text.Length <= limit && !text.Any(c => char.IsControl(c) || c is '<' or '>' or '\u202E')
            ? text
            : string.Empty;
    }
}
