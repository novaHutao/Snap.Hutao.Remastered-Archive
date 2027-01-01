// Licensed under the MIT license.

using Snap.Hutao.Remastered.Service.Hutao;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static Snap.Hutao.Remastered.Service.Calendar.PublicCalendarData;

namespace Snap.Hutao.Remastered.Service.Calendar;

internal sealed record WishBanner(int Id, DateTimeOffset Start, DateTimeOffset End);
internal sealed record WishTally(WishBanner Banner, DateTimeOffset Updated, long Users, long Pulls, long Legendary, double Average, double Median);
internal sealed record WishTallies(List<WishTally> Rows, bool Partial);

internal sealed partial class PublicFeedClient
{
    private const string BannerDirectory = "https://raw.githubusercontent.com/MadeBaruna/paimon-moe/main/src/data/banners.js";
    private const string BannerMirror = "https://cdn.jsdelivr.net/gh/MadeBaruna/paimon-moe@main/src/data/banners.js";
    private const string TallyEndpoint = "https://api.paimon.moe/wish?banner=";

    internal async Task<PublicReport<WishTallies>> GetWishTalliesAsync(string cacheRoot, bool last, bool refresh, CancellationToken token)
    {
        PublicReport<List<WishBanner>> calendar = await ReportAsync(cacheRoot, "paimon-banners", refresh, LoadCalendarAsync,
            ReadBannerDirectory, _ => false, token).ConfigureAwait(false);
        if (calendar.Data is null)
        {
            return new(null);
        }

        List<WishBanner> selected = Select(clock.GetUtcNow());
        if (selected.Count == 0)
        {
            return new(new([], false), calendar.Cached, StatisticsProvider.Paimon);
        }

        PublicReport<WishTally>[] reports = await Task.WhenAll(selected.Select(banner =>
        {
            string id = banner.Id.ToString(CultureInfo.InvariantCulture);
            return ReportAsync(cacheRoot, $"paimon-wish-{id}", refresh, () => GetPublicBytesAsync(TallyEndpoint + id, token),
                root => ReadWishTally(root, banner, clock.GetUtcNow()), _ => false, token);
        })).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (!selected.SequenceEqual(Select(clock.GetUtcNow())))
        {
            return new(null);
        }

        List<WishTally> rows = [.. reports.Select(report => report.Data).OfType<WishTally>()];
        return rows.Count == 0 ? new(null) : new(new(rows, rows.Count != selected.Count),
            reports.Any(report => report.Cached), StatisticsProvider.Paimon);

        async Task<byte[]?> LoadCalendarAsync()
        {
            // Both hosts publish the same public file. Only the normalized and
            // validated dates enter the cache, even on an HTTP 200 block page.
            foreach (string endpoint in new[] { BannerDirectory, BannerMirror })
            {
                byte[]? bytes = await GetPublicBytesAsync(endpoint, token).ConfigureAwait(false);
                if (bytes is not null && NormalizeBannerDirectory(Encoding.UTF8.GetString(bytes)) is { } json)
                {
                    using JsonDocument dates = JsonDocument.Parse(json);
                    if (ReadBannerDirectory(dates.RootElement) is not null)
                    {
                        return json;
                    }
                }
            }

            return null;
        }

        List<WishBanner> Select(DateTimeOffset now)
        {
            // Dates follow the Asia banner calendar. Never use the final array
            // entry unconditionally: it may be upcoming or long since ended.
            List<WishBanner> result = [];
            foreach (var group in calendar.Data.GroupBy(item => item.Id / 100000))
            {
                WishBanner? choice = group.LastOrDefault(item => last
                    ? item.End < now && now - item.End < TimeSpan.FromDays(45)
                    : item.Start <= now && item.End >= now);
                if (choice is not null)
                {
                    result.Add(choice);
                }
            }

            return result;
        }
    }

    // Wish Tally uses 300000/400000/500000 + the one-based position within
    // each list (https://github.com/MadeBaruna/paimon-moe). Read only the
    // literal date fields, never execute the file or follow URLs in it. Reject
    // structural changes rather than silently shifting all subsequent IDs.
    internal static byte[]? NormalizeBannerDirectory(string source)
    {
        if (source.Length is 0 or > MaximumBytes)
        {
            return null;
        }

        using StringReader lines = new(source);
        using MemoryStream buffer = new();
        using Utf8JsonWriter writer = new(buffer);
        writer.WriteStartArray();
        int group = 0;
        bool entry = false;
        string? start = null;
        string? end = null;
        while (lines.ReadLine() is { } line)
        {
            line = line.TrimEnd();
            if (line.Length == 0 || line.TrimStart().StartsWith("//", StringComparison.Ordinal))
            {
                continue;
            }

            if (group == 0)
            {
                group = line switch
                {
                    "  characters: [" => 3,
                    "  weapons: [" => 4,
                    "  chronicled: [" => 5,
                    _ => 0,
                };
            }
            else if (!entry && line == "  ],")
            {
                group = 0;
            }
            else if (!entry && line == "    {")
            {
                entry = true;
                start = end = null;
            }
            else if (entry && line == "    },")
            {
                if (start is null || end is null)
                {
                    return null;
                }

                writer.WriteStartObject();
                writer.WriteNumber("group", group);
                writer.WriteString("start", start);
                writer.WriteString("end", end);
                writer.WriteEndObject();
                entry = false;
            }
            else if (!entry || !line.StartsWith("      ", StringComparison.Ordinal))
            {
                return null;
            }
            else if (line.StartsWith("      start:", StringComparison.Ordinal))
            {
                if (start is not null || !ReadLiteral(line, out start))
                {
                    return null;
                }
            }
            else if (line.StartsWith("      end:", StringComparison.Ordinal))
            {
                if (end is not null || !ReadLiteral(line, out end))
                {
                    return null;
                }
            }
        }

        writer.WriteEndArray();
        writer.Flush();
        return group == 0 ? buffer.ToArray() : null;

        static bool ReadLiteral(string line, out string? value)
        {
            string literal = line[(line.IndexOf(':') + 1)..].Trim();
            bool valid = literal.Length == 22 && literal[0] is '\'' or '"' && literal[^2] == literal[0] && literal[^1] == ',';
            value = valid ? literal[1..^2] : null;
            return valid;
        }
    }

    internal static List<WishBanner>? ReadBannerDirectory(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() is 0 or > 4096)
        {
            return null;
        }

        List<WishBanner> banners = [];
        int current = 2;
        int index = 0;
        foreach (JsonElement row in root.EnumerateArray())
        {
            long group = Number(row, "group");
            if (group == current + 1 && group <= 5)
            {
                current++;
                index = 0;
            }

            if (current < 3 || group != current || !Date("start", out DateTime start) || !Date("end", out DateTime end)
                || start.Year < 2020 || end.Year > 9998 || end <= start || end - start > TimeSpan.FromDays(90))
            {
                return null;
            }

            WishBanner banner = new((current * 100000) + ++index, new(start, TimeSpan.FromHours(8)), new(end, TimeSpan.FromHours(8)));
            if (index > 1 && banners[^1].End >= banner.Start)
            {
                return null;
            }

            banners.Add(banner);

            bool Date(string key, out DateTime date) => DateTime.TryParseExact(Text(row, key, 19),
                "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out date);
        }

        return current == 5 ? banners : null;
    }

    internal static WishTally? ReadWishTally(JsonElement root, WishBanner banner, DateTimeOffset now)
    {
        JsonElement total = Property(root, "total");
        long users = Number(total, "users");
        long pulls = Number(total, "all");
        long legendary = Number(total, "legendary");
        long rare = Number(total, "rare");
        JsonElement days = Property(root, "pullByDay");
        int limit = banner.Id / 100000 == 4 ? 80 : 90;
        if (!Timestamp(root, "time", out DateTimeOffset updated) || updated > now.AddMinutes(10) || updated < banner.Start ||
            users <= 0 || users > pulls || legendary <= 0 || legendary > pulls || rare < 0 || rare > pulls - legendary ||
            !Metric("pityAverage", out double mean) || !Metric("median", out double median) ||
            days.ValueKind != JsonValueKind.Array || days.GetArrayLength() is 0 or > 96)
        {
            return null;
        }

        // There is no echoed banner ID. Verify the actual day series as well
        // as the fixed ID in the request/cache key. The service bins by UTC day.
        DateTime? prior = null;
        foreach (JsonElement day in days.EnumerateArray())
        {
            if (!Timestamp(day, "day", out DateTimeOffset value))
            {
                return null;
            }

            DateTime date = value.UtcDateTime.Date;
            if (date < banner.Start.Date.AddDays(-1) || date > banner.End.Date.AddDays(1) ||
                date > updated.UtcDateTime.Date.AddDays(1) || date <= prior ||
                (prior is null && date > banner.Start.Date.AddDays(1)))
            {
                return null;
            }

            prior = date;
        }

        return new(banner, updated, users, pulls, legendary, mean, median);

        static bool Timestamp(JsonElement item, string key, out DateTimeOffset time) =>
            DateTimeOffset.TryParseExact(Text(item, key, 40), "yyyy-MM-dd'T'HH:mm:ss.FFFFFFFK", CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out time);

        bool Metric(string key, out double number)
        {
            JsonElement field = Property(Property(root, key), "legendary");
            number = 0;
            return field.ValueKind == JsonValueKind.Number && field.TryGetDouble(out number) && number >= 1 && number <= limit;
        }
    }
}
