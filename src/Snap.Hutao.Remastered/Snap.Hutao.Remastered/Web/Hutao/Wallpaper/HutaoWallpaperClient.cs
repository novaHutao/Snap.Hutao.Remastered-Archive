// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.DependencyInjection.Annotation.HttpClient;
using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.Web.Endpoint.Hutao;
using Snap.Hutao.Remastered.Web.Hutao.PublicData;
using Snap.Hutao.Remastered.Web.Request.Builder;
using Snap.Hutao.Remastered.Web.Request.Builder.Abstraction;
using Snap.Hutao.Remastered.Web.Response;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Web.Hutao.Wallpaper;

[HttpClient(HttpClientConfiguration.Default)]
public sealed partial class HutaoWallpaperClient
{
    private const string BingWallpaperUrl = "https://www.bing.com/HPImageArchive.aspx?format=js&idx=0&n=1&mkt=zh-CN";
    private const string HoYoPlayCnUrl = "https://hyp-api.mihoyo.com/hyp/hyp-connect/api/getAllGameBasicInfo?launcher_id=jGHBHlcOq1&language=zh-cn";
    private const string HoYoPlayOsUrl = "https://sg-hyp-api.hoyoverse.com/hyp/hyp-connect/api/getAllGameBasicInfo?launcher_id=VYTpXlbWo8&language=en-us";

    private readonly IHttpRequestMessageBuilderFactory httpRequestMessageBuilderFactory;
    private readonly IHutaoEndpointsFactory hutaoEndpointsFactory;
    private readonly ILogger<HutaoWallpaperClient> logger;
    private readonly HutaoUserOptions hutaoUserOptions;
    private readonly HttpClient httpClient;

    [GeneratedConstructor]
    public partial HutaoWallpaperClient(IServiceProvider serviceProvider, HttpClient httpClient);

    public async ValueTask<Response<Wallpaper>> GetBingWallpaperAsync(CancellationToken token = default)
    {
        if (await TryFetchBingWallpaperAsync(token).ConfigureAwait(false) is { } wallpaper)
        {
            return new(0, "OK", wallpaper);
        }

        return Web.Response.Response.DefaultIfNull<Response<Wallpaper>>(null);
    }

    public async ValueTask<Response<Wallpaper>> GetLauncherWallpaperAsync(CancellationToken token = default)
    {
        if (await TryFetchHoYoPlayWallpaperAsync(HoYoPlayCnUrl, token).ConfigureAwait(false) is { } cnWallpaper)
        {
            return new(0, "OK", cnWallpaper);
        }

        if (await TryFetchHoYoPlayWallpaperAsync(HoYoPlayOsUrl, token).ConfigureAwait(false) is { } osWallpaper)
        {
            return new(0, "OK", osWallpaper);
        }

        return Web.Response.Response.DefaultIfNull<Response<Wallpaper>>(null);
    }

    public async ValueTask<Response<Wallpaper>> GetTodayWallpaperAsync(CancellationToken token = default)
    {
        Response<Wallpaper> launcher = await GetLauncherWallpaperAsync(token).ConfigureAwait(false);
        if (launcher.ReturnCode == 0 && launcher.Data is not null)
        {
            return launcher;
        }

        return await GetBingWallpaperAsync(token).ConfigureAwait(false);
    }

    private async ValueTask<Wallpaper?> TryFetchBingWallpaperAsync(CancellationToken token)
    {
        string? json = await TryGetStringAsync(BingWallpaperUrl, token).ConfigureAwait(false);
        if (json is not null && PublicDataParsers.TryParseBingWallpaper(json, out PublicDataParsers.ParsedWallpaper? parsed) && parsed is not null)
        {
            return ToWallpaper(parsed);
        }

        return null;
    }

    private async ValueTask<Wallpaper?> TryFetchHoYoPlayWallpaperAsync(string url, CancellationToken token)
    {
        string? json = await TryGetStringAsync(url, token).ConfigureAwait(false);
        if (json is not null && PublicDataParsers.TryParseHoYoPlayWallpaper(json, out PublicDataParsers.ParsedWallpaper? parsed) && parsed is not null)
        {
            return ToWallpaper(parsed);
        }

        return null;
    }

    private async ValueTask<string?> TryGetStringAsync(string url, CancellationToken token)
    {
        try
        {
            using CancellationTokenSource timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(10));
            HttpRequestMessageBuilder builder = httpRequestMessageBuilderFactory.Create()
                .SetRequestUri(url)
                .Get();

            using HttpResponseMessage response = await httpClient.SendAsync(builder.HttpRequestMessage, HttpCompletionOption.ResponseContentRead, timeout.Token).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                return null;
            }

            return await response.Content.ReadAsStringAsync(timeout.Token).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
        {
            logger.LogWarning(ex, "Failed to fetch public wallpaper from {Url}", url);
            return null;
        }
    }

    private static Wallpaper? ToWallpaper(PublicDataParsers.ParsedWallpaper parsed)
    {
        if (!Uri.TryCreate(parsed.Url, UriKind.Absolute, out Uri? url))
        {
            return null;
        }

        if (!Uri.TryCreate(parsed.SourceUrl, UriKind.Absolute, out Uri? sourceUrl))
        {
            sourceUrl = url;
        }

        return new()
        {
            Url = url,
            SourceUrl = sourceUrl,
            Author = parsed.Author,
            Uploader = parsed.Uploader,
        };
    }
}