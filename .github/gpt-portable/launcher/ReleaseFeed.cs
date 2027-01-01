// Licensed under the MIT license.
using Snap.Hutao.Remastered.Service.Calendar;
using System.Text.Json;

internal static class ReleaseFeed
{
    internal static Version? LatestVersion()
    {
        using var handler = new HttpClientHandler { AllowAutoRedirect = false };
        using var client = new HttpClient(handler) { MaxResponseContentBufferSize = 4 * 1024 * 1024 };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("Snap-Hutao-Remastered-Archive/2.0");
        using var timeout = new CancellationTokenSource(TimeSpan.FromMilliseconds(2500));
        return ResolveAsync(client, timeout.Token).WaitAsync(timeout.Token).GetAwaiter().GetResult();
    }

    internal static async Task<Version?> ResolveAsync(HttpClient client, CancellationToken token)
    {
        using var response = await client.GetAsync(Md3Feed.Url, token);
        if (!response.IsSuccessStatusCode) return null;
        using var releases = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync(token));
        return Md3Feed.Newest(releases.RootElement);
    }
}
