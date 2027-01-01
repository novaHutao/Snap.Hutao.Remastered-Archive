// Licensed under the MIT license.

using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.Web.Hutao.GachaLog;
using Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss;
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Snap.Hutao.Remastered.Service.Calendar;

internal sealed partial class PublicFeedClient
{
    // Only aggregate reads are allowed here. In particular, no Homa endpoint
    // factory, cookie container, bearer token, account, or player UID is involved.
    private const string StatisticsOrigin = Web.Endpoint.Hutao.PublicServiceRoutes.Api + "/";
    private const string KiraraOrigin = Web.Endpoint.Hutao.PublicServiceRoutes.Kirara + "/";
    private const int MaxReportBytes = 5 * MaximumBytes;

    internal async Task<PublicReport<AbyssSample>> GetAbyssAsync(string cacheRoot, bool last, bool refresh, CancellationToken token)
    {
        int season = PublicStatistics.Season(clock.GetUtcNow()) - (last ? 1 : 0);
        PublicReport<AbyssSample> report = await ReadAsync(StatisticsProvider.Kirara).ConfigureAwait(false);
        if (Current() && report.Data is not { Summary.SpiralAbyssTotal: > 0, Partial: false })
        {
            // Use a single population for every floor, the overview and ownership.
            PublicReport<AbyssSample> other = await ReadAsync(StatisticsProvider.Extended).ConfigureAwait(false);
            if (report.Data is null || (other.Data is { Summary.SpiralAbyssTotal: > 0 } fallback &&
                (report.Data.Summary.SpiralAbyssTotal == 0 || !fallback.Partial)))
            {
                report = other;
            }
        }

        return Current() ? report : new(null);

        async Task<PublicReport<AbyssSample>> ReadAsync(StatisticsProvider provider)
        {
            bool kirara = provider == StatisticsProvider.Kirara;
            string origin = kirara ? KiraraOrigin : StatisticsOrigin;
            string name = kirara ? $"kirara-abyss-{season}" : $"abyss-{season}";
            PublicReport<AbyssSample> snapshot = await ReportAsync(cacheRoot, name, refresh, () => LoadAsync(origin),
                root => PublicStatistics.ReadAbyss(root, season, clock.GetUtcNow()), data => data.Partial, token).ConfigureAwait(false);

            return snapshot with { Provider = snapshot.Data is null ? StatisticsProvider.None : provider };
        }

        bool Current() => season == PublicStatistics.Season(clock.GetUtcNow()) - (last ? 1 : 0);

        async Task<byte[]?> LoadAsync(string origin)
        {
            JsonElement summary = await AggregateAsync($"Statistics/Overview?Last={last}", token, origin).ConfigureAwait(false);
            Overview? overview = PublicStatistics.ReadSummary(summary, season, clock.GetUtcNow());
            if (overview is null || !Current())
            {
                return null;
            }

            using MemoryStream buffer = new();
            using Utf8JsonWriter writer = new(buffer);
            writer.WriteStartObject();
            writer.WritePropertyName("summary");
            summary.WriteTo(writer);
            if (overview.SpiralAbyssTotal > 0)
            {
                // These endpoints lack a season ID. Cache the set together with
                // the verified summary, never as mixable Current / Last entries.
                string[] names = ["usage", "appearance", "holding", "teams"];
                string[] paths = ["Avatar/UtilizationRate", "Avatar/AttendanceRate", "Avatar/HoldingRate", "Team/Combination"];
                JsonElement[] data = await Task.WhenAll(paths.Select(path =>
                    AggregateAsync($"Statistics/{path}?Last={last}", token, origin))).ConfigureAwait(false);
                for (int i = 0; i < names.Length; i++)
                {
                    if (data[i].ValueKind == JsonValueKind.Array)
                    {
                        writer.WritePropertyName(names[i]);
                        data[i].WriteTo(writer);
                    }
                }
            }

            writer.WriteEndObject();
            writer.Flush();
            return Current() ? buffer.ToArray() : null;
        }
    }

    internal async Task<PublicReport<TheaterSample>> GetTheaterAsync(string cacheRoot, bool last, bool refresh, CancellationToken token)
    {
        int season = PublicStatistics.Season(clock.GetUtcNow(), true) - (last ? 1 : 0);
        PublicReport<TheaterSample> report = await ReadAsync(StatisticsProvider.Kirara).ConfigureAwait(false);
        if (Current() && report.Data is not { Records: > 0, Rates.Count: > 0 })
        {
            PublicReport<TheaterSample> other = await ReadAsync(StatisticsProvider.Extended).ConfigureAwait(false);
            if (report.Data is null || other.Data is { Records: > 0, Rates.Count: > 0 })
            {
                report = other;
            }
        }

        return Current() ? report : new(null);

        bool Current() => season == PublicStatistics.Season(clock.GetUtcNow(), true) - (last ? 1 : 0);

        async Task<PublicReport<TheaterSample>> ReadAsync(StatisticsProvider provider)
        {
            bool kirara = provider == StatisticsProvider.Kirara;
            string name = kirara ? $"kirara-theater-{season}" : $"theater-{season}";
            // A Kirara snapshot from the season just ended is historical.
            // Only for that view, retain it throughout the following month.
            bool history = kirara && last;
            PublicReport<TheaterSample> snapshot = await ReportAsync(cacheRoot, name, refresh, LoadAsync,
                Parse, sample => sample is { Records: > 0, Rates.Count: 0 }, token,
                history ? TimeSpan.FromDays(62) : null).ConfigureAwait(false);
            return snapshot with { Provider = snapshot.Data is null ? StatisticsProvider.None : provider };

            TheaterSample? Parse(JsonElement data)
            {
                TheaterSample? sample = PublicStatistics.ReadTheater(data, season, clock.GetUtcNow());
                if (history && (sample is not { Records: > 0, Rates.Count: > 0 } ||
                    PublicStatistics.Season(DateTimeOffset.FromUnixTimeMilliseconds(sample.Timestamp), true) != season))
                {
                    return null;
                }

                return sample;
            }

            async Task<byte[]?> LoadAsync()
            {
                // Kirara ignores Last and always serves the current season. A
                // matching local snapshot is its only valid historical report.
                if (kirara && last)
                {
                    return null;
                }

                JsonElement data = kirara
                    ? await AggregateAsync("RoleCombat/Statistics", token, KiraraOrigin).ConfigureAwait(false)
                    : await AggregateAsync($"RoleCombat/Statistics?Last={last}", token).ConfigureAwait(false);
                return data.ValueKind == JsonValueKind.Object ? System.Text.Encoding.UTF8.GetBytes(data.GetRawText()) : null;
            }
        }
    }

    // This response has no banner ID. Never cache and relabel it after a banner change.
    internal async Task<PublicReport<GachaEventStatistics>> GetWishStatisticsAsync(CancellationToken token)
    {
        const string route = "GachaLog/Statistics/CurrentEventStatistics";
        GachaEventStatistics? first = PublicStatistics.ReadWishes(await AggregateAsync(route, token, KiraraOrigin).ConfigureAwait(false));
        if (first is not null && PublicStatistics.PullCount(first) > 0)
        {
            return new(first, Provider: StatisticsProvider.Kirara);
        }

        GachaEventStatistics? second = PublicStatistics.ReadWishes(await AggregateAsync(route, token).ConfigureAwait(false));
        if (second is not null && (first is null || PublicStatistics.PullCount(second) > 0))
        {
            return new(second, Provider: StatisticsProvider.Extended);
        }

        return first is null ? new(null) : new(first, Provider: StatisticsProvider.Kirara);
    }

    private async Task<JsonElement> AggregateAsync(string endpoint, CancellationToken token, string origin = StatisticsOrigin)
    {
        byte[]? bytes = await GetPublicBytesAsync(origin + endpoint, token).ConfigureAwait(false);
        if (bytes is null)
        {
            return default;
        }

        try
        {
            using JsonDocument document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 16 });
            return PublicStatistics.Payload(document.RootElement).Clone();
        }
        catch (JsonException)
        {
            return default;
        }
    }

    private async Task<byte[]?> GetPublicBytesAsync(string url, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        try
        {
            using HttpResponseMessage response = await client.GetAsync(url, token).ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            return await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or OperationCanceledException)
        {
            token.ThrowIfCancellationRequested();
            return null;
        }
    }

    private async Task<PublicReport<T>> ReportAsync<T>(string cacheRoot, string name, bool refresh,
        Func<Task<byte[]?>> load, Func<JsonElement, T?> parse, Func<T, bool> partial, CancellationToken token, TimeSpan? maxAge = null) where T : class
    {
        token.ThrowIfCancellationRequested();
        string path = Path.Combine(cacheRoot, "PublicStatistics", name + ".json");
        T? previous = null;
        try
        {
            FileInfo file = new(path);
            if (file.Exists && file.Length is > 0 and <= MaxReportBytes && !file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                TimeSpan age = clock.GetUtcNow().UtcDateTime - file.LastWriteTimeUtc;
                if (age >= TimeSpan.Zero && age <= (maxAge ?? TimeSpan.FromHours(48)))
                {
                    using FileStream stream = file.OpenRead();
                    byte[] bytes = new byte[file.Length];
                    await stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
                    previous = Parse(bytes);
                    if (!refresh && previous is not null && age < TimeSpan.FromMinutes(20))
                    {
                        return new(previous, true);
                    }
                }
            }
        }
        catch (Exception ex) when (ex is IOException or JsonException or UnauthorizedAccessException)
        {
            // Retry a corrupt or interrupted cache read via the public endpoint.
        }

        byte[]? raw = await load().ConfigureAwait(false);
        token.ThrowIfCancellationRequested();
        if (raw is { Length: > 0 and <= MaxReportBytes } && Parse(raw) is { } result)
        {
            if (!partial(result))
            {
                await SaveAsync(path, raw, token).ConfigureAwait(false);
                return new(result);
            }

            // A partial response should not evict a complete same-season report.
            if (previous is null)
            {
                return new(result);
            }
        }

        return new(previous, previous is not null);

        T? Parse(byte[] bytes)
        {
            try
            {
                using JsonDocument document = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 20 });
                return parse(document.RootElement);
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
