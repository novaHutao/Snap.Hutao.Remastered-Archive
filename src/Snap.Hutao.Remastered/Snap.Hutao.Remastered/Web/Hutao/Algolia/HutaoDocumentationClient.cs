// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Snap.Hutao.Remastered.Core.DependencyInjection.Annotation.HttpClient;
using Snap.Hutao.Remastered.Web.Request.Builder;
using Snap.Hutao.Remastered.Web.Request.Builder.Abstraction;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Web.Hutao.Algolia;

[HttpClient(HttpClientConfiguration.Default)]
public sealed partial class HutaoDocumentationClient
{
    private const string AlgoliaApiKey = "aafa0eaba2214bded2ddc1af584ecc5d";
    private const string AlgoliaApplicationId = "PVBV16QZ0S";
    private const string AlgolianetIndexesQueries = $"https://PVBV16QZ0S-1.algolianet.com/1/indexes/*/queries";

    private readonly IHttpRequestMessageBuilderFactory httpRequestMessageBuilderFactory;
    private readonly HttpClient httpClient;

    [GeneratedConstructor]
    public partial HutaoDocumentationClient(IServiceProvider serviceProvider, HttpClient httpClient);

    public async ValueTask<AlgoliaResponse?> QueryAsync(string query, string language, CancellationToken token = default)
    {
        AlgoliaRequestsWrapper data = new()
        {
            Requests =
            [
                new AlgoliaRequest
                {
                    Query = query,
                    IndexName = "hutao",
                    Params = $"""facetFilters=["lang:{language}"]""",
                },
            ],
        };

        HttpRequestMessageBuilder builder = httpRequestMessageBuilderFactory.Create()
            .SetRequestUri(AlgolianetIndexesQueries)
            .SetHeader("x-algolia-api-key", AlgoliaApiKey)
            .SetHeader("x-algolia-application-id", AlgoliaApplicationId)
            .PostJson(data);

        AlgoliaResponse? response = await builder.SendAsync<AlgoliaResponse>(httpClient, token).ConfigureAwait(false);
        if (response?.Results is { Count: > 0 })
        {
            foreach (AlgoliaResult result in response.Results)
            {
                if (result.Hits is null)
                {
                    continue;
                }

                foreach (AlgoliaHit hit in result.Hits)
                {
                    if (!string.IsNullOrWhiteSpace(hit.Url)
                        && (hit.Url.Contains("snaphutaorp.org", StringComparison.OrdinalIgnoreCase)
                            || hit.Url.Contains("hutaorp.org", StringComparison.OrdinalIgnoreCase)))
                    {
                        hit.Url = RewriteLegacyDocUrl(hit.Url);
                    }
                }
            }
        }

        return response;
    }

    private static string RewriteLegacyDocUrl(string originalUrl)
    {
        if (!Uri.TryCreate(originalUrl, UriKind.Absolute, out Uri? uri))
        {
            return "https://github.com/wangdage12/Snap.Hutao.Docs/tree/main/docs";
        }

        string path = uri.AbsolutePath.Trim('/');
        if (string.IsNullOrEmpty(path))
        {
            return "https://github.com/wangdage12/Snap.Hutao.Docs/tree/main/docs";
        }

        if (path.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            path = path[..^5] + ".md";
        }
        else if (!path.EndsWith(".md", StringComparison.OrdinalIgnoreCase))
        {
            path += ".md";
        }

        return $"https://github.com/wangdage12/Snap.Hutao.Docs/blob/main/docs/{path}";
    }
}