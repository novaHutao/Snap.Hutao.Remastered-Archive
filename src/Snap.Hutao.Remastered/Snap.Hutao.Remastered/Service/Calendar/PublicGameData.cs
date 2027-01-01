// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using static Snap.Hutao.Remastered.Service.Calendar.PublicCalendarData;

namespace Snap.Hutao.Remastered.Service.Calendar;

internal sealed record GameNotice(int Id, int Category, string Label, string Title, string Subtitle, string Banner,
    DateTimeOffset Start, DateTimeOffset End);

internal sealed record GameNoticeContent(int Id, string Html);

internal sealed record DailyReward(string Name, string Icon, int Count);

internal static partial class PublicGameData
{
    // Official responses use wall times in data.timezone, not the PC's local zone.
    public static List<GameNotice> ReadNotices(JsonElement root, long now)
    {
        JsonElement data = Property(root, "data");
        JsonElement timeZone = Property(data, "timezone");
        if (Number(root, "retcode") != 0 || timeZone.ValueKind != JsonValueKind.Number ||
            !timeZone.TryGetInt32(out int hours) || hours is < -14 or > 14)
        {
            return [];
        }

        HashSet<int> seen = [];
        List<GameNotice> notices = [];
        foreach (JsonElement group in Array(data, "list").Take(16))
        {
            long category = Number(group, "type_id");
            if (category is not (1 or 2 or 26))
            {
                continue;
            }

            string label = Text(group, "type_label");
            foreach (JsonElement item in Array(group, "list").Take(64))
            {
                long id = Number(item, "ann_id");
                string title = PlainText(item, "title");
                string subtitle = PlainText(item, "subtitle");
                if (id is <= 0 or > int.MaxValue || title.Length == 0 ||
                    !TryTime(item, "start_time", hours, out DateTimeOffset start) ||
                    !TryTime(item, "end_time", hours, out DateTimeOffset end) ||
                    end <= start || end.ToUnixTimeSeconds() <= now || !seen.Add((int)id))
                {
                    continue;
                }

                notices.Add(new((int)id, (int)category, label, title, subtitle.Length > 0 ? subtitle : title,
                    Image(item, "banner"), start, end));
            }
        }

        return notices;
    }

    public static List<GameNoticeContent> ReadContents(JsonElement root, long now)
    {
        List<GameNoticeContent> result = [];
        if (Number(root, "retcode") == 0)
        {
            foreach (JsonElement row in Array(Property(root, "data"), "list").Take(192))
            {
                long id = Number(row, "ann_id");
                JsonElement html = Property(row, "content");
                if (id is > 0 and <= int.MaxValue && html.ValueKind == JsonValueKind.String &&
                    html.GetString() is { Length: > 0 and <= 262144 } content)
                {
                    result.Add(new((int)id, content));
                }
            }
        }

        return result;
    }

    public static List<DailyReward> ReadRewards(JsonElement root, long now)
    {
        JsonElement data = Property(root, "data");
        if (Number(root, "retcode") != 0 || Number(data, "month") != RewardMonth(now).Month)
        {
            return [];
        }

        List<DailyReward> rewards = [];
        foreach (JsonElement row in Array(data, "awards").Take(32))
        {
            string name = Text(row, "name");
            long count = Number(row, "cnt");
            string icon = Image(row, "icon");
            // Never renumber an incomplete or malformed calendar.
            if (name.Length == 0 || icon.Length == 0 || count is <= 0 or > int.MaxValue)
            {
                return [];
            }

            rewards.Add(new(name, icon, (int)count));
        }

        return rewards.Count is >= 28 and <= 31 ? rewards : [];
    }

    public static DateTimeOffset RewardMonth(long now) => DateTimeOffset.FromUnixTimeSeconds(now).ToOffset(TimeSpan.FromHours(8));

    private static string Image(JsonElement item, string key)
    {
        string address = Text(item, key, 2048);
        return Uri.TryCreate(address, UriKind.Absolute, out Uri? uri) && uri.Scheme == Uri.UriSchemeHttps &&
            uri.IsDefaultPort && uri.UserInfo.Length == 0 &&
            (uri.Host.EndsWith(".mihoyo.com", StringComparison.OrdinalIgnoreCase) ||
             uri.Host.EndsWith(".hoyoverse.com", StringComparison.OrdinalIgnoreCase) ||
             uri.Host.EndsWith(".hoyolab.com", StringComparison.OrdinalIgnoreCase)) ? uri.AbsoluteUri : string.Empty;
    }

    private static string PlainText(JsonElement item, string key)
    {
        JsonElement value = Property(item, key);
        if (value.ValueKind != JsonValueKind.String || value.GetString() is not { Length: > 0 and <= 512 } raw)
        {
            return string.Empty;
        }

        return LineBreaks.Replace(raw, " ").Trim();
    }

    private static bool TryTime(JsonElement item, string key, int hours, out DateTimeOffset time)
    {
        time = default;
        if (!DateTime.TryParseExact(Text(item, key), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture,
            DateTimeStyles.None, out DateTime value) || value.Year is < 2000 or > 2100)
        {
            return false;
        }

        time = new DateTimeOffset(value, TimeSpan.FromHours(hours));
        return true;
    }

    [GeneratedRegex(@"<[^>]{0,120}>|[\r\n\t\u202E]+", RegexOptions.CultureInvariant)]
    private static partial Regex LineBreaks { get; }
}
