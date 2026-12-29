// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.DependencyInjection.Annotation.HttpClient;
using Snap.Hutao.Remastered.Web.Endpoint.Hoyolab;
using Snap.Hutao.Remastered.Web.Request.Builder;
using Snap.Hutao.Remastered.Web.Request.Builder.Abstraction;
using Snap.Hutao.Remastered.Web.Response;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Web.Hoyolab.Hk4e.Common.Announcement;

[HttpClient(HttpClientConfiguration.Default)]
public sealed partial class AnnouncementClient
{
    private readonly IHttpRequestMessageBuilderFactory httpRequestMessageBuilderFactory;
    private readonly IApiEndpointsFactory apiEndpointsFactory;
    private readonly HttpClient httpClient;

    [GeneratedConstructor]
    public partial AnnouncementClient(IServiceProvider serviceProvider, HttpClient httpClient);

    public async ValueTask<Response<AnnouncementWrapper>> GetAnnouncementsAsync(string languageCode, Region region, CancellationToken token = default)
    {
        string primaryUrl = apiEndpointsFactory.Create(region.IsOversea()).AnnList(languageCode, region);
        Response<AnnouncementWrapper> primary = await SendAnnouncementRequestAsync<AnnouncementWrapper>(primaryUrl, token).ConfigureAwait(false);
        if (primary.ReturnCode == 0 && primary.Data is not null)
        {
            return primary;
        }

        if (TryGetFallbackAnnouncementUrl(primaryUrl, region.IsOversea()) is { } fallbackUrl)
        {
            Response<AnnouncementWrapper> fallback = await SendAnnouncementRequestAsync<AnnouncementWrapper>(fallbackUrl, token).ConfigureAwait(false);
            if (fallback.ReturnCode == 0 && fallback.Data is not null)
            {
                return fallback;
            }
        }

        return primary;
    }

    public async ValueTask<Response<ListWrapper<AnnouncementContent>>> GetAnnouncementContentsAsync(string languageCode, Region region, CancellationToken token = default)
    {
        string primaryUrl = apiEndpointsFactory.Create(region.IsOversea()).AnnContent(languageCode, region);
        Response<ListWrapper<AnnouncementContent>> primary = await SendAnnouncementRequestAsync<ListWrapper<AnnouncementContent>>(primaryUrl, token).ConfigureAwait(false);
        if (primary.ReturnCode == 0 && primary.Data is not null)
        {
            return primary;
        }

        if (TryGetFallbackAnnouncementUrl(primaryUrl, region.IsOversea()) is { } fallbackUrl)
        {
            Response<ListWrapper<AnnouncementContent>> fallback = await SendAnnouncementRequestAsync<ListWrapper<AnnouncementContent>>(fallbackUrl, token).ConfigureAwait(false);
            if (fallback.ReturnCode == 0 && fallback.Data is not null)
            {
                return fallback;
            }
        }

        return primary;
    }

    private async ValueTask<Response<T>> SendAnnouncementRequestAsync<T>(string url, CancellationToken token)
        where T : class
    {
        HttpRequestMessageBuilder builder = httpRequestMessageBuilderFactory.Create()
            .SetRequestUri(url)
            .Get();

        Response<T>? resp = await builder
            .SendAsync<Response<T>>(httpClient, token)
            .ConfigureAwait(false);

        return Response.Response.DefaultIfNull(resp);
    }

    private static string? TryGetFallbackAnnouncementUrl(string primaryUrl, bool isOversea)
    {
        if (!Uri.TryCreate(primaryUrl, UriKind.Absolute, out Uri? uri))
        {
            return null;
        }

        string fallbackHost = isOversea ? "hk4e-api-os-static.hoyoverse.com" : "hk4e-api-static.mihoyo.com";
        if (string.Equals(uri.Host, fallbackHost, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return primaryUrl.Replace($"://{uri.Host}", $"://{fallbackHost}", StringComparison.OrdinalIgnoreCase);
    }
}