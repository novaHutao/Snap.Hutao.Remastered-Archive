// Licensed under the MIT license.

using Snap.Hutao.Remastered.Service.Announcement;
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Snap.Hutao.Remastered.Test.RuntimeBehavior;

[TestClass]
public sealed class HomeNoticeTest
{
    private const string First = """{"id":"a","message":"First"}""";
    private const string Second = """{"id":"b","message":"Second"}""";
    private const string Holiday = """
        {"enabled":true,"announcements":[
          {"id":"holiday","message":{"zh-CN":"2027 新年好","zh-Hant":"新年快樂","en":"Happy New Year"},
           "type":"celebration","startTime":"2027-01-01T00:00:00+08:00","endTime":"2027-01-08T00:00:00+08:00"},
          {"target":"md3","id":"m","message":"MD3","dismissible":false},
          {"target":"original","id":"o","message":"Original"}
        ]}
        """;
    private static readonly DateTimeOffset Start = new(2026, 12, 31, 16, 0, 0, TimeSpan.Zero);
    private readonly string root = Path.Combine(Path.GetTempPath(), "HutaoNotices", Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }

    [TestMethod]
    public void HomeNoticeSelectsOneActiveItemForEachEdition()
    {
        HomeNoticeFeed feed = Parse(Holiday);
        Assert.AreEqual("o", feed.Select("original", "en", Start.AddTicks(-1), "")?.Id);
        Assert.AreEqual("holiday", feed.Select("md3", "en", Start, "")?.Id);
        Assert.AreEqual("holiday", feed.Select("original", "en", Start.AddDays(7).AddTicks(-1), "")?.Id);
        Assert.AreEqual("m", feed.Select("md3", "en", Start.AddDays(7), "m")?.Id);
        Assert.AreEqual("o", feed.Select("original", "en", Start.AddDays(7), "")?.Id);
    }

    [TestMethod]
    public void HomeNoticeSupportsLocalizedAndPlainText()
    {
        HomeNoticeFeed feed = Parse(Holiday);
        Assert.AreEqual("2027 新年好", feed.Select("original", "zh-Hans", Start, "")?.Text);
        Assert.AreEqual("新年快樂", feed.Select("md3", "zh-TW", Start, "")?.Text);
        Assert.AreEqual("Happy New Year", feed.Select("md3", "es-ES", Start, "")?.Text);
        Assert.AreEqual("First", Parse(First).Select("md3", "zh-CN", Start, "")?.Text);
    }

    [TestMethod]
    public void HomeNoticeDismissalDoesNotHideNextId()
    {
        string dismissed = HomeNoticeFeed.Remember("a", "holiday");
        Assert.IsNull(Parse(Holiday).Select("original", "en", Start, dismissed));
        Assert.IsNull(Parse(First).Select("md3", "en", Start, dismissed));
        Assert.AreEqual("b", Parse(Second).Select("md3", "en", Start, dismissed)?.Id);
        Assert.AreEqual("a|holiday", HomeNoticeFeed.Remember(dismissed, "holiday"));
    }

    [TestMethod]
    public void HomeNoticeAllowsOnlyRepositoryPages()
    {
        const string github = "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive";
        string Linked(string url) => $$"""{"id":"n","title":"Release","url":"{{url}}","buttonText":"Open"}""";
        Assert.AreEqual(github + "/releases", Parse(Linked(github + "/releases")).Select("md3", "en", Start, "")?.Link?.AbsoluteUri);
        foreach (string url in new[] { "file:///C:/test", "javascript:alert(1)", "http://github.com", "https://github.com.evil.example/",
            github + "-copy/releases", github + "/releases/download/tool.exe", github + "/issues/../../other",
            github + "/issues/%2f", github + "/releases?next=other", github + "/settings", "https://other@github.com/test" })
        {
            Reject(Linked(url));
        }
    }

    [TestMethod]
    public void HomeNoticeRejectsBrokenOrAmbiguousFeeds()
    {
        foreach (string bad in new[] { "[]", "null", "{}", "<html>blocked</html>", """{"id":"a","title":1}""",
            """{"id":"a","id":"b","message":"Duplicate"}""", """{"id":"a","target":"typo","message":"?"}""",
            """{"id":"a","message":"x","startTime":"2027-01-01T08:00:00"}""", Holiday.Replace("01-08", "01-01"),
            Holiday.Replace("\"m\"", "\"o\""), First.Replace("First", new string('x', 321)), new string(' ', 65537) })
        {
            Reject(bad);
        }
        Assert.IsNull(Parse("""{"enabled":false}""").Select("original", "en", Start, ""));
        Assert.IsNull(Parse("""{"announcements":[]}""").Select("original", "en", Start, ""));
    }

    [TestMethod]
    public async Task HomeNoticeRefreshIsSharedAndDoesNotRequireANewBinary()
    {
        Clock clock = new();
        Responses handler = new(First, Second);
        using HomeNoticeClient client = new(handler, clock);
        Assert.IsNull(await client.ReadAsync(root, false, CancellationToken.None));
        Assert.AreEqual("a", await CurrentId(client));
        clock.Now = clock.Now.AddMinutes(29);
        Assert.AreEqual("a", await CurrentId(client));
        Assert.AreEqual(1, handler.Urls.Count);
        clock.Now = clock.Now.AddMinutes(1);
        Assert.AreEqual("b", await CurrentId(client));
        Assert.AreEqual(2, handler.Urls.Count);
        Assert.AreEqual(HomeNoticeClient.RawUrl, handler.Urls[0]);
    }

    [TestMethod]
    public async Task HomeNoticeFallsBackAndKeepsLastValidCacheWhenOffline()
    {
        Clock clock = new();
        Responses handler = new("<html>", First, "broken", null);
        using HomeNoticeClient client = new(handler, clock);
        Assert.AreEqual("a", await CurrentId(client));
        Assert.AreEqual(HomeNoticeClient.ApiUrl, handler.Urls[1]);
        clock.Now = clock.Now.AddMinutes(30);
        Assert.AreEqual("a", await CurrentId(client));
        string file = Path.Combine(root, "Announcements", "home.json");
        Assert.AreEqual(First, File.ReadAllText(file));
        using HomeNoticeClient restarted = new(new Responses(null, null, null, null), clock);
        Assert.AreEqual("a", await CurrentId(restarted));
        clock.Now = clock.Now.AddDays(2);
        Assert.IsNull(await CurrentId(restarted));
    }

    [TestMethod]
    public async Task HomeNoticeDisabledReplacesDiskAndInMemoryCopies()
    {
        Clock clock = new();
        using HomeNoticeClient client = new(new Responses(First, """{"enabled":false}"""), clock);
        Assert.AreEqual("a", await CurrentId(client));
        clock.Now = clock.Now.AddMinutes(31);
        Assert.IsNull(await CurrentId(client));
        using HomeNoticeClient restarted = new(new Responses(null, null), clock);
        Assert.IsNull(await CurrentId(restarted));
    }

    [TestMethod]
    public async Task HomeNoticeInvalidDiskOrOversizeResponseDoesNotPreventRecovery()
    {
        Directory.CreateDirectory(Path.Combine(root, "Announcements"));
        File.WriteAllText(Path.Combine(root, "Announcements", "home.json"), "bad");
        using HomeNoticeClient client = new(new Responses(new string('x', 65537), Second));
        Assert.IsNull(await client.ReadAsync(root, false, CancellationToken.None));
        Assert.AreEqual("b", await CurrentId(client));
    }

    private static HomeNoticeFeed Parse(string json) => HomeNoticeFeed.Parse(Encoding.UTF8.GetBytes(json));

    private static void Reject(string json)
    {
        try
        {
            Parse(json);
            Assert.Fail("Unexpected valid Home notice");
        }
        catch (JsonException)
        {
        }
    }

    private async Task<string?> CurrentId(HomeNoticeClient client)
    {
        HomeNoticeFeed? feed = await client.ReadAsync(root, true, CancellationToken.None);
        return feed?.Select("original", "en", Start, "")?.Id;
    }

    private sealed class Clock : TimeProvider
    {
        internal DateTimeOffset Now { get; set; } = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class Responses(params string?[] replies) : HttpMessageHandler
    {
        internal List<string> Urls { get; } = [];

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.IsNull(request.Headers.Authorization);
            Assert.IsFalse(request.Headers.Contains("Cookie"));
            Assert.AreEqual(HttpMethod.Get, request.Method);
            if (request.RequestUri!.AbsoluteUri == HomeNoticeClient.ApiUrl)
            {
                Assert.AreEqual("application/vnd.github.raw+json", request.Headers.Accept.ToString());
            }

            string? reply = replies[Urls.Count];
            Urls.Add(request.RequestUri.AbsoluteUri);
            return Task.FromResult(reply is null ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) :
                new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(reply) });
        }
    }
}
