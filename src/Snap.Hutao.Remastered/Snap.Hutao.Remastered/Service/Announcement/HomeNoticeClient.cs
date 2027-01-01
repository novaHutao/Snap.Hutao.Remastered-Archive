// Licensed under the MIT license.

using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Snap.Hutao.Remastered.Service.Announcement;

// This client has no account handlers, no cookies and no access to release selection.
internal sealed class HomeNoticeClient : IDisposable
{
    internal const string RawUrl = "https://raw.githubusercontent.com/novaHutao/Snap.Hutao.Remastered-Archive/main/announcements/home.json";
    internal const string ApiUrl = "https://api.github.com/repositories/1512115161/contents/announcements/home.json?ref=main";
    private static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(30);
    private readonly SemaphoreSlim gate = new(1, 1);
    private readonly TimeProvider clock;
    private readonly HttpClient http;
    private HomeNoticeFeed? current;
    private DateTimeOffset stored;
    private DateTimeOffset? checkedAt;
    private bool loaded;

    internal HomeNoticeClient(HttpMessageHandler handler, TimeProvider? clock = null)
    {
        this.clock = clock ?? TimeProvider.System;
        http = new HttpClient(handler)
        {
            Timeout = TimeSpan.FromSeconds(5),
            MaxResponseContentBufferSize = HomeNoticeFeed.MaximumBytes,
        };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Hutao-Home-Notices/1.0");
    }

    internal static HomeNoticeClient Shared { get; } = new(new SocketsHttpHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false,
        ActivityHeadersPropagator = null,
        ConnectTimeout = TimeSpan.FromSeconds(3),
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        AutomaticDecompression = DecompressionMethods.All,
    });

    // The first frame can use disk without waiting for GitHub. Rate limiting is per
    // process so switching pages does not poll every time Home is opened.
    internal async Task<HomeNoticeFeed?> ReadAsync(string cacheRoot, bool refresh, CancellationToken token)
    {
        await gate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            string path = Path.Combine(cacheRoot, "Announcements", "home.json");
            DateTimeOffset now = clock.GetUtcNow();
            if (!loaded)
            {
                await ReadCacheAsync(path, now, token).ConfigureAwait(false);
                loaded = true;
            }

            if (refresh && (!checkedAt.HasValue || now < checkedAt.Value || now - checkedAt.Value >= Interval))
            {
                foreach (string url in new[] { RawUrl, ApiUrl })
                {
                    try
                    {
                        using HttpRequestMessage request = new(HttpMethod.Get, url);
                        if (url == ApiUrl)
                        {
                            request.Headers.Accept.ParseAdd("application/vnd.github.raw+json");
                        }

                        using HttpResponseMessage response = await http.SendAsync(request, token).ConfigureAwait(false);
                        if (response.StatusCode != HttpStatusCode.OK)
                        {
                            continue;
                        }

                        byte[] data = await response.Content.ReadAsByteArrayAsync(token).ConfigureAwait(false);
                        HomeNoticeFeed incoming = HomeNoticeFeed.Parse(data);
                        token.ThrowIfCancellationRequested();
                        current = incoming;
                        stored = clock.GetUtcNow();
                        await SaveAsync(path, data, token).ConfigureAwait(false);
                        break;
                    }
                    catch (Exception error) when (error is HttpRequestException or IOException or JsonException or
                        InvalidOperationException or OperationCanceledException)
                    {
                        token.ThrowIfCancellationRequested();
                    }
                }

                checkedAt = now;
            }

            TimeSpan age = clock.GetUtcNow() - stored;
            return age >= TimeSpan.Zero && age < Lifetime ? current : null;
        }
        finally
        {
            gate.Release();
        }
    }

    public void Dispose()
    {
        http.Dispose();
        gate.Dispose();
    }

    private static async Task SaveAsync(string path, byte[] data, CancellationToken token)
    {
        string temp = $"{path}.{Guid.NewGuid():N}.tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            try
            {
                await File.WriteAllBytesAsync(temp, data, token).ConfigureAwait(false);
                File.Move(temp, path, overwrite: true);
            }
            finally
            {
                File.Delete(temp);
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // A read-only profile may still display this session's validated response.
        }
    }

    private async Task ReadCacheAsync(string path, DateTimeOffset now, CancellationToken token)
    {
        try
        {
            FileInfo file = new(path);
            if (file.Exists && file.Length is > 0 and <= HomeNoticeFeed.MaximumBytes &&
                !file.Attributes.HasFlag(FileAttributes.ReparsePoint))
            {
                DateTimeOffset written = file.LastWriteTimeUtc;
                if (now >= written && now - written < Lifetime)
                {
                    using FileStream stream = file.OpenRead();
                    byte[] bytes = new byte[file.Length];
                    await stream.ReadExactlyAsync(bytes, token).ConfigureAwait(false);
                    current = HomeNoticeFeed.Parse(bytes);
                    stored = written;
                }
            }
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException or JsonException or InvalidOperationException)
        {
            // A damaged cache must never prevent a live request.
        }
    }
}
