// Licensed under the MIT license.

using Snap.Hutao.Remastered.Service.Hutao;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using static Snap.Hutao.Remastered.Service.Calendar.PublicCalendarData;

namespace Snap.Hutao.Remastered.Service.Calendar;

internal sealed record CommunityCharacter(string Chinese, string English, int Used, int Owned, double[] Constellations);
internal sealed record CommunityTeam(string[] Members, int First, int Second);
internal sealed record CommunitySample(int Season, int Count, DateTimeOffset Updated, int? PreviousId,
    List<CommunityCharacter> Characters, List<CommunityTeam> Teams);

internal sealed partial class PublicFeedClient
{
    private const string CommunityUrl = "https://api.yshelper.com/ys/getAbyssRank.php?lang=zh-Hans";

    internal async Task<PublicReport<CommunitySample>> GetCommunityAsync(
        string cacheRoot, bool last, bool refresh, CancellationToken token)
    {
        int season = PublicStatistics.Season(clock.GetUtcNow()) - (last ? 1 : 0);
        var report = await ReportAsync(cacheRoot, $"yshelper-{season}", refresh, LoadAsync,
            data => ReadCommunity(data, season, clock.GetUtcNow()),
            data => data.Count > 0 && data.Teams.Count == 0, token).ConfigureAwait(false);
        return Current() ? report : new(null);

        bool Current() => season == PublicStatistics.Season(clock.GetUtcNow()) - (last ? 1 : 0);

        async Task<byte[]?> LoadAsync()
        {
            string url = CommunityUrl;
            if (last)
            {
                // The service ignores schedule=2. Only the version ID published
                // by the current report selects the actual previous period.
                CommunitySample? current = (await GetCommunityAsync(cacheRoot, false, false, token).ConfigureAwait(false)).Data;
                if (current?.PreviousId is not int id || current.Season != season + 1 || !Current())
                {
                    return null;
                }

                url += "&version=" + id.ToString(CultureInfo.InvariantCulture);
            }

            try
            {
                using HttpResponseMessage response = await client.GetAsync(url, token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                byte[] raw = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
                using JsonDocument doc = JsonDocument.Parse(raw, new JsonDocumentOptions { MaxDepth = 16 });
                return Current() ? raw : null;
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
                return null;
            }
        }
    }

    internal static CommunitySample? ReadCommunity(JsonElement data, int expected, DateTimeOffset now)
    {
        long count = Number(data, "top_own");
        string start = Text(data, "update");
        int date = start.IndexOf("20", StringComparison.Ordinal);
        JsonElement results = Property(data, "result");
        if (Number(data, "code") != 200 || count is < 0 or > int.MaxValue || results.ValueKind != JsonValueKind.Array ||
            date < 0 || start.Length < date + 10 ||
            !DateTime.TryParseExact(start.AsSpan(date, 10), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime first) ||
            first.Day != 16 || !DateTime.TryParseExact(Text(data, "last_update"), "yyyy-MM-dd HH:mm",
                CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime update))
        {
            return null;
        }

        DateTimeOffset began = new(first.AddHours(4), TimeSpan.FromHours(8));
        DateTimeOffset updated = new(update, TimeSpan.FromHours(8));
        if (PublicStatistics.Season(began) != expected || began > now || updated < began || updated > now.AddMinutes(10))
        {
            return null;
        }

        // top_own is the valid sample count. Check it against the provider's
        // human-readable description before using it as a denominator.
        string description = Text(data, "tips", 256);
        int marker = description.IndexOf("有效样本", StringComparison.Ordinal);
        if (marker >= 0)
        {
            string number = new(description.Skip(marker + 4).TakeWhile(char.IsAsciiDigit).ToArray());
            if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out int effective) || effective != count)
            {
                return null;
            }
        }

        long[] history = [.. Array(data, "history_list").Take(2).Select(row => Number(row, "value"))];
        int? previousId = history.Length == 2 && history[0] is > 0 and <= 100000 && history[1] >= 0 && history[1] < history[0]
            ? (int)history[1] : null;
        if (count == 0)
        {
            return new(expected, 0, updated, previousId, [], []);
        }

        if (results.GetArrayLength() < 1 || results[0].ValueKind != JsonValueKind.Array)
        {
            return null;
        }

        List<CommunityCharacter> characters = [];
        Dictionary<string, string> byIcon = new(StringComparer.Ordinal);
        HashSet<string> seen = new(StringComparer.Ordinal);
        // Only the tier groups carry both identities and constellation shares.
        // The other arrays contain alternate orderings of the same characters.
        foreach (JsonElement group in results[0].EnumerateArray().Take(24))
        {
            foreach (JsonElement row in Array(group, "list").Take(256))
            {
                string name = Text(row, "name", 40);
                long used = Number(row, "use");
                long owned = Number(row, "own");
                if (name.Length == 0 || used < 0 || owned <= 0 || used > owned || owned > count || !seen.Add(name))
                {
                    continue;
                }

                if (characters.Count >= 512)
                {
                    return null;
                }

                characters.Add(new(name, Text(row, "ename", 72), (int)used, (int)owned, used > 0 ? Constellations(row) : []));
                string key = Text(row, "avatar", 512);
                // Image URLs are opaque join keys only. Never download remote
                // portraits from this payload or guess a character by position.
                if (key.Length != 0 && !byIcon.TryAdd(key, name))
                {
                    byIcon[key] = string.Empty;
                }
            }
        }

        if (characters.Count == 0)
        {
            return null;
        }

        List<CommunityTeam> teams = [];
        if (results.GetArrayLength() >= 4 && results[3].ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement row in results[3].EnumerateArray().Take(200))
            {
                long firstHalf = Number(row, "up_use_num");
                long secondHalf = Number(row, "down_use_num");
                long uses = Number(row, "use");
                if (firstHalf < 0 || secondHalf < 0 || uses <= 0 || uses > count || firstHalf + secondHalf != uses)
                {
                    continue;
                }

                string[] party = [.. Array(row, "role").Take(5).Select(Resolve)];
                if (party.Length is >= 1 and <= 4 && party.All(name => name.Length > 0) && party.Distinct().Count() == party.Length)
                {
                    teams.Add(new(party, (int)firstHalf, (int)secondHalf));
                }
            }
        }

        return new(expected, (int)count, updated, previousId, characters, teams);

        string Resolve(JsonElement role)
        {
            string key = Text(role, "avatar", 512);
            if (key is "https://upload-bbs.mihoyo.com/game_record/genshin/character_icon/UI_AvatarIcon_PlayerGirl.png"
                or "https://upload-bbs.mihoyo.com/game_record/genshin/character_icon/UI_AvatarIcon_PlayerBoy.png")
            {
                return seen.Contains("旅行者") ? "旅行者" : string.Empty;
            }

            return byIcon.GetValueOrDefault(key, string.Empty);
        }

        static double[] Constellations(JsonElement row)
        {
            double[] values = new double[7];
            for (int i = 0; i < values.Length; i++)
            {
                JsonElement field = Property(row, $"c{i}_rate");
                if (field.ValueKind != JsonValueKind.Number || !field.TryGetDouble(out double rate) || rate is < 0 or > 100)
                {
                    return [];
                }

                values[i] = rate / 100;
            }

            return Math.Abs(values.Sum() - 1) < 0.01 ? values : [];
        }
    }
}
