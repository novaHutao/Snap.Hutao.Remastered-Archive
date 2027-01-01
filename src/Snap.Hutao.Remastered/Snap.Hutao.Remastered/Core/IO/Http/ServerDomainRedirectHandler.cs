// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Web;
using Snap.Hutao.Remastered.Web.Endpoint.Hutao;
using System.Net;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Core.IO.Http;

/// <summary>
/// Global redirect handler.
/// Since SocketsHttpHandler.AllowAutoRedirect=false,
/// this handler manually follows all 3xx responses, rewriting domains as needed.
/// Reuses the original HttpRequestMessage to preserve HttpCompletionOption and other properties.
/// </summary>
[Service(ServiceLifetime.Transient)]
public sealed partial class ServerDomainRedirectHandler : DelegatingHandler
{
    private const int MaxRedirects = 5;

    // The application's DefaultConfiguration adds a device identifier and
    // machine name. Never reuse that client or its cookie jar for public assets.
    private static readonly HttpMessageInvoker Assets = new(new SocketsHttpHandler
    {
        UseCookies = false,
        AllowAutoRedirect = false,
        ActivityHeadersPropagator = null,
        ConnectTimeout = TimeSpan.FromSeconds(8),
        PooledConnectionLifetime = TimeSpan.FromMinutes(10),
        MaxConnectionsPerServer = 8,
    });

    private readonly IServerDomainService serverDomain;
    private readonly HttpMessageInvoker assets;

    public ServerDomainRedirectHandler(IServerDomainService serverDomain)
        : this(serverDomain, Assets)
    {
    }

    internal ServerDomainRedirectHandler(IServerDomainService serverDomain, HttpMessageInvoker assets)
    {
        this.serverDomain = serverDomain;
        this.assets = assets;
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        if (PublicServiceRoutes.Retired(request.RequestUri))
        {
            return Gone(request);
        }

        if (PublicServiceRoutes.IsPublicOrigin(request.RequestUri))
        {
            // Public content cannot receive session headers, bodies or non-GET requests.
            if (!PublicServiceRoutes.IsPublicAsset(request.RequestUri!) ||
                request.Method != HttpMethod.Get || request.Content is not null ||
                request.Headers.Authorization is not null || request.Headers.Contains("Cookie") ||
                request.Headers.Contains("x-hutao-island-identifier"))
            {
                return Gone(request);
            }

            // Only carry validators (metadata ETags) and download ranges. The
            // fresh message excludes all device, account and tracing headers.
            using HttpRequestMessage asset = new(HttpMethod.Get, request.RequestUri);
            asset.Headers.Range = request.Headers.Range;
            asset.Headers.IfRange = request.Headers.IfRange;
            asset.Headers.IfModifiedSince = request.Headers.IfModifiedSince;
            foreach (var validator in request.Headers.IfNoneMatch)
            {
                asset.Headers.IfNoneMatch.Add(validator);
            }

            HttpResponseMessage download = await assets.SendAsync(asset, cancellationToken).ConfigureAwait(false);
            download.RequestMessage = request;
            return download;
        }

        HttpResponseMessage response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);

        int redirectCount = 0;
        while (IsRedirectStatusCode(response.StatusCode) && redirectCount < MaxRedirects)
        {
            Uri? location = response.Headers.Location;
            if (location is null || !location.IsAbsoluteUri)
            {
                return response;
            }

            // Rewrite domain if needed (backup ↔ primary)
            Uri target = RewriteDomainIfNeeded(location);

            if (PublicServiceRoutes.Retired(target) || PublicServiceRoutes.IsPublicOrigin(target))
            {
                response.Dispose();
                return Gone(request);
            }

            response.Dispose();

            // 301/302/303 → GET + clear body
            // 307/308 → preserve method + body
            request.RequestUri = target;
            if (response.StatusCode is not HttpStatusCode.RedirectKeepVerb and not HttpStatusCode.PermanentRedirect)
            {
                request.Method = HttpMethod.Get;
                request.Content = null;
            }

            response = await base.SendAsync(request, cancellationToken).ConfigureAwait(false);
            redirectCount++;
        }

        return response;
    }

    private static HttpResponseMessage Gone(HttpRequestMessage request)
    {
        return new(HttpStatusCode.Gone) { RequestMessage = request };
    }

    private static bool IsRedirectStatusCode(HttpStatusCode statusCode)
    {
        return (int)statusCode is >= 300 and < 400;
    }

    private Uri RewriteDomainIfNeeded(Uri location)
    {
        return serverDomain.IsBackupMode()
            ? serverDomain.RewriteHostToCurrentMode(location) ?? location
            : location;
    }
}
