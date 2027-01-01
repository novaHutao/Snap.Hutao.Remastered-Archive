using System.Net;
using Snap.Hutao.Remastered.Service.Calendar;

const string valid = """
    {"draft":false,"prerelease":false,"tag_name":"2.0.0",
    "html_url":"https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/2.0.0",
    "assets":[{"name":"Snap.Hutao.Remastered-Archive-2.0.0-Portable-Full-win-x64.zip","state":"uploaded","size":500},
              {"name":"SHA256SUMS.txt","state":"uploaded","size":50}]}
    """;
var winui = valid.Replace("2.0.0", "0.1.3");
var otherMd3 = valid.Replace("2.0.0", "1.0.0");
var next = valid.Replace("2.0.0", "2.0.1");
static async Task Check(Version? expected, string feed)
{
    using var client = new HttpClient(new Fixture(feed));
    if (await ReleaseFeed.ResolveAsync(client, CancellationToken.None) != expected)
        throw new Exception("Unexpected update selection");
}

foreach (string invalid in new[] { winui, otherMd3, valid.Replace("2.0.0", "2.0.0.101"), valid.Replace("\"2.0.0\"", "\"v2.0.0\""),
    valid.Replace("false","true"), valid.Replace("uploaded","failed"), valid.Replace("SHA256SUMS","other"),
    valid.Replace("github.com","example.org"), valid.Replace("Full","Update"), "{}", "null" })
    await Check(null, $"[{invalid}]");
await Check(null, valid);
await Check(new Version(2,0,1), $"[{winui},{otherMd3},{next},{valid}]");
await Check(new Version(2,0,0), $"[{valid},{winui}]");
Console.WriteLine("MD3 feed isolation passed");

sealed class Fixture(string feed) : HttpMessageHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
    {
        if (request.RequestUri?.AbsoluteUri != Md3Feed.Url) throw new Exception("Wrong feed");
        return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(feed) });
    }
}