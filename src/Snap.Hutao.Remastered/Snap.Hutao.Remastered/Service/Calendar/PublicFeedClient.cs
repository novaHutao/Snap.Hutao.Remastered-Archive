// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Snap.Hutao.Remastered.Service.Calendar;

// Deliberately isolated from all account-aware HTTP clients and message handlers.
// No credentials, cookies, UI notification handler, automatic redirects or background polling.
internal sealed partial class PublicFeedClient : IDisposable
{
    private const int MaximumBytes = 512 * 1024;
    private readonly HttpClient client;
    private readonly TimeProvider clock;

    internal PublicFeedClient(HttpMessageHandler handler, TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System;
        client = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(6),
            MaxResponseContentBufferSize = MaximumBytes,
        };
    }

    public static PublicFeedClient Shared { get; } = new(new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false,
        ActivityHeadersPropagator = null,
        AutomaticDecompression = DecompressionMethods.All,
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        ConnectTimeout = TimeSpan.FromSeconds(4),
    });

    public Task<List<PublicActivity>> GetScheduleAsync(string languageCode, string cacheRoot, CancellationToken token)
    {
        (string lang, _) = Languages(languageCode);
        return ReadAsync($"https://api.ennead.cc/mihoyo/genshin/calendar?lang={lang}",
            Path.Combine(cacheRoot, "Calendar", $"schedule-{lang}.json"), TimeSpan.FromMinutes(20), TimeSpan.FromDays(1),
            PublicCalendarData.ReadSchedule, token);
    }

    public Task<List<PublicBirthday>> GetBirthdaysAsync(string languageCode, string cacheRoot, CancellationToken token)
    {
        (_, string lang) = Languages(languageCode);
        return ReadAsync($"https://gi.yatta.moe/api/v2/{lang}/avatar",
            Path.Combine(cacheRoot, "Calendar", $"birthdays-{lang}.json"), TimeSpan.FromDays(1), TimeSpan.FromDays(30),
            PublicCalendarData.ReadBirthdays, token);
    }

    public void Dispose() => client.Dispose();

    private static (string Schedule, string Birthdays) Languages(string code) => code switch
    {
        "zh-cn" => (code, "chs"),
        "zh-tw" => (code, "cht"),
        "ja-jp" => (code, "jp"),
        "ko-kr" => (code, "kr"),
        "de-de" or "es-es" or "fr-fr" or "id-id" or "it-it" or "pt-pt" or "ru-ru" or "th-th" or "tr-tr" or "vi-vn" => (code, code[..2]),
        _ => ("en-us", "en"),
    };

    private async Task<List<T>> ReadAsync<T>(string url, string path, TimeSpan fresh, TimeSpan maxAge,
        Func<JsonElement, long, List<T>> parse, CancellationToken token, bool signGame = false, string? alternateUrl = null)
    {
        token.ThrowIfCancellationRequested();
        List<T> cached = [];
        try
        {
            FileInfo file = new(path);
            if (file.Exists && file.Length is > 0 and <= MaximumBytes && !file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                TimeSpan age = clock.GetUtcNow().UtcDateTime - file.LastWriteTimeUtc;
                if (age >= TimeSpan.Zero && age <= maxAge)
                {
                    using FileStream stream = file.OpenRead();
                    byte[] bytes = new byte[file.Length];
                    await stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
                    cached = Parse(bytes);
                    if (age <= fresh && cached.Count > 0)
                    {
                        return cached;
                    }
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException)
        {
            // A partial or unreadable cache must not prevent a live request.
        }

        // Only the official news API has a second host. Both addresses use the
        // same region and share a validated cache. Never follow a response URL.
        string[] endpoints = alternateUrl is null ? [url] : [url, alternateUrl];
        foreach (string endpoint in endpoints)
        {
            token.ThrowIfCancellationRequested();
            try
            {
                using HttpRequestMessage request = new(HttpMethod.Get, endpoint);
                if (signGame)
                {
                    request.Headers.Add("x-rpc-signgame", "hk4e");
                }

                using HttpResponseMessage response = await client.SendAsync(request, token).ConfigureAwait(false);
                response.EnsureSuccessStatusCode();
                byte[] bytes = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
                List<T> result = Parse(bytes);
                if (result.Count > 0)
                {
                    await SaveAsync(path, bytes, token).ConfigureAwait(false);
                    return result;
                }
            }
            catch (Exception error) when (error is HttpRequestException or IOException or JsonException or OperationCanceledException)
            {
                token.ThrowIfCancellationRequested();
            }
        }

        return cached;

        List<T> Parse(byte[] bytes)
        {
            using JsonDocument json = JsonDocument.Parse(bytes, new JsonDocumentOptions { MaxDepth = 16 });
            return parse(json.RootElement, clock.GetUtcNow().ToUnixTimeSeconds());
        }
    }

    private static async Task SaveAsync(string path, byte[] bytes, CancellationToken token)
    {
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            try
            {
                await File.WriteAllBytesAsync(temp, bytes, token).ConfigureAwait(false);
                File.Move(temp, path, overwrite: true);
            }
            finally
            {
                File.Delete(temp);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Read-only portable installations can still use the in-memory result.
        }
    }
}
