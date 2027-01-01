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

internal sealed record GuideIndex(uint Avatar, int Chinese, int International);
internal sealed record PublicPicture(Uri Image, Uri Source, string Credit, string Publisher);
internal sealed record PublicPairing(uint Id, Dictionary<uint, double> Avatars, Dictionary<uint, double> Weapons);
internal sealed record PairingSample(OverviewInfo Info, List<PublicPairing> Entries, StatisticsProvider Provider);
internal sealed record OverviewInfo(int Season, int Total);

internal sealed partial class PublicFeedClient
{
    private const string LauncherImages = "https://hyp-api.mihoyo.com/hyp/hyp-connect/api/getAllGameBasicInfo?launcher_id=jGHBHlcOq1&language=zh-cn&game_id=1Z8W5NHUQb";
    private const string BingArchive = "https://www.bing.com/HPImageArchive.aspx?format=js&idx=0&n=1&mkt=zh-CN";

    // Explicit Settings check only. This reads version metadata, never a download
    // URL, and leaves actual installation and SHA-256 checks to the portable updater.
    internal async Task<Version?> GetPortableVersionAsync(CancellationToken token)
    {
        try
        {
            using HttpRequestMessage request = new(HttpMethod.Get, Md3Feed.Url);
            request.Headers.UserAgent.ParseAdd("Snap.Hutao.Remastered-Archive/2.0.0");
            using HttpResponseMessage response = await client.SendAsync(request, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            using JsonDocument document = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false));
            return Md3Feed.Newest(document.RootElement);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or JsonException or OperationCanceledException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    public async Task<GuideIndex?> GuideForAsync(uint avatar, string cacheRoot, CancellationToken token)
    {
        List<GuideIndex> guides = await ReadAsync(StatisticsOrigin + "strategy/all", Path.Combine(cacheRoot, "Wiki", "official-ids.json"),
            TimeSpan.FromDays(1), TimeSpan.FromDays(30), ReadIndex, token).ConfigureAwait(false);
        return guides.Find(entry => entry.Avatar == avatar);
    }

    internal static List<GuideIndex> ReadIndex(JsonElement root, long now)
    {
        JsonElement data = PublicStatistics.Payload(root);
        List<GuideIndex> guides = [];
        if (data.ValueKind == JsonValueKind.Object)
        {
            foreach (JsonProperty item in data.EnumerateObject().Take(512))
            {
                if (!uint.TryParse(item.Name, NumberStyles.None, CultureInfo.InvariantCulture, out uint avatar) ||
                    avatar is < 10000000 or > 19999999)
                {
                    continue;
                }

                long chinese = Number(item.Value, "mys_strategy_id");
                long international = Number(item.Value, "hoyolab_strategy_id");
                if (chinese is > 0 and <= int.MaxValue || international is > 0 and <= int.MaxValue)
                {
                    guides.Add(new(avatar, chinese is > 0 and <= int.MaxValue ? (int)chinese : 0,
                        international is > 0 and <= int.MaxValue ? (int)international : 0));
                }
            }
        }

        return guides;
    }

    internal async Task<PublicPicture?> GetPictureAsync(bool bing, bool rotate, string cacheRoot, CancellationToken token)
    {
        string name = bing ? "bing" : "launcher";
        List<PublicPicture> pictures = await ReadAsync<PublicPicture>(bing ? BingArchive : LauncherImages,
            Path.Combine(cacheRoot, "Wallpapers", name + ".json"), TimeSpan.FromHours(3), TimeSpan.FromDays(2),
            bing ? ReadBing : ReadLauncher, token).ConfigureAwait(false);
        if (pictures.Count == 0)
        {
            // The mirror supplies a URL, never image bytes or executable content.
            // Accept only the same first-party image hosts as the direct feeds.
            string kind = bing ? "bing" : rotate ? "today" : "hoyoplay";
            JsonElement data = await AggregateAsync("wallpaper/" + kind, token).ConfigureAwait(false);
            return Picture(bing, Text(data, "url", 1024), Text(data, "author", 240));
        }

        int day = DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(8)).DateTime).DayNumber;
        return pictures[rotate ? day % pictures.Count : 0];
    }

    internal static List<PublicPicture> ReadBing(JsonElement root, long now)
    {
        JsonElement item = Array(root, "images").FirstOrDefault();
        string path = Text(item, "url", 1024);
        return path.StartsWith("/th?", StringComparison.Ordinal) &&
            Picture(true, "https://www.bing.com" + path, Text(item, "copyright", 240)) is { } picture ? [picture] : [];
    }

    internal static List<PublicPicture> ReadLauncher(JsonElement root, long now)
    {
        if (Number(root, "retcode") != 0)
        {
            return [];
        }

        List<PublicPicture> results = [];
        foreach (JsonElement game in Array(Property(root, "data"), "game_info_list").Take(12))
        {
            if (Text(Property(game, "game"), "biz") != "hk4e_cn")
            {
                continue;
            }

            foreach (JsonElement item in Array(game, "backgrounds").Take(32))
            {
                if (Picture(false, Text(Property(item, "background"), "url", 1024), "miHoYo") is { } picture)
                {
                    results.Add(picture);
                }
            }
        }

        return results;
    }

    private static PublicPicture? Picture(bool bing, string value, string author)
    {
        if (!Uri.TryCreate(value, UriKind.Absolute, out Uri? uri) || uri.Scheme != Uri.UriSchemeHttps ||
            !uri.IsDefaultPort || uri.UserInfo.Length != 0 || uri.Fragment.Length != 0)
        {
            return null;
        }

        if (bing)
        {
            return uri.IdnHost == "www.bing.com" && uri.AbsolutePath == "/th" && uri.Query.StartsWith("?id=OHR.", StringComparison.Ordinal)
                ? new(uri, new("https://www.bing.com/"), author, "Bing") : null;
        }

        return uri.IdnHost == "launcher-webstatic.mihoyo.com" && uri.AbsolutePath.StartsWith("/launcher-public/", StringComparison.Ordinal) &&
            Path.GetExtension(uri.AbsolutePath).ToLowerInvariant() is ".webp" or ".jpg" or ".png"
            ? new(uri, new("https://ys.mihoyo.com/"), "miHoYo", "HoYoPlay") : null;
    }

    // Public pairing endpoints contain all users' aggregates. The selected ID
    // is resolved locally, so scrolling never sends the selected character.
    internal async Task<PairingSample?> GetPairingsAsync(bool character, string cacheRoot, CancellationToken token)
    {
        return await GetPairingsAsync(character, cacheRoot, StatisticsProvider.Kirara, token).ConfigureAwait(false)
            ?? await GetPairingsAsync(character, cacheRoot, StatisticsProvider.Extended, token).ConfigureAwait(false);
    }

    private async Task<PairingSample?> GetPairingsAsync(bool character, string cacheRoot, StatisticsProvider provider, CancellationToken token)
    {
        string origin = provider == StatisticsProvider.Kirara ? KiraraOrigin : StatisticsOrigin;
        string prefix = provider == StatisticsProvider.Kirara ? "kirara-" : string.Empty;
        int season = PublicStatistics.Season(clock.GetUtcNow());
        string rootPath = Path.Combine(cacheRoot, "PublicStatistics");
        List<OverviewInfo> info = await ReadAsync(origin + "Statistics/Overview?Last=False",
            Path.Combine(rootPath, $"{prefix}pairing-summary-{season}.json"), TimeSpan.FromHours(1), TimeSpan.FromDays(1),
            (root, _) => PublicStatistics.ReadSummary(PublicStatistics.Payload(root), season, clock.GetUtcNow()) is { } summary
                ? new List<OverviewInfo> { new(season, summary.SpiralAbyssTotal) } : [], token).ConfigureAwait(false);
        if (info.Count == 0 || info[0].Total == 0)
        {
            return null;
        }

        string kind = character ? "Avatar" : "Weapon";
        List<PublicPairing> rows = await ReadAsync(origin + $"Statistics/{kind}/{kind}Collocation?Last=False",
            Path.Combine(rootPath, $"{prefix}pairs-{kind}-{season}.json"), TimeSpan.FromHours(1), TimeSpan.FromDays(1),
            (root, _) => ReadPairings(root, character), token).ConfigureAwait(false);
        return rows.Count > 0 && season == PublicStatistics.Season(clock.GetUtcNow()) ? new(info[0], rows, provider) : null;
    }

    internal static List<PublicPairing> ReadPairings(JsonElement root, bool character)
    {
        JsonElement data = PublicStatistics.Payload(root);
        List<PublicPairing> results = [];
        if (data.ValueKind == JsonValueKind.Array)
        {
            foreach (JsonElement row in data.EnumerateArray().Take(1024))
            {
                long id = Number(row, character ? "AvatarId" : "WeaponId");
                if (character ? id is >= 10000000 and <= 19999999 : id is >= 10000 and <= 99999)
                {
                    results.Add(new((uint)id, PublicStatistics.ReadRates(row, "Avatars"), PublicStatistics.ReadRates(row, "Weapons", true)));
                }
            }
        }

        return results;
    }
}
