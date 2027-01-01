// Licensed under the MIT license.

using Snap.Hutao.Remastered.Service.Calendar;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Snap.Hutao.Remastered.Test.RuntimeBehavior;

[TestClass]
public sealed class PublicGameFeedTest
{
    private const long Now = 1798339200;
    private const string Notices = """
        {"retcode":0,"data":{"timezone":8,"list":[
          {"type_id":26,"type_label":"千星奇域","list":[
            {"ann_id":26,"title":"Wonderland","start_time":"2026-12-01 10:00:00","end_time":"2027-01-25 12:00:00","banner":"file:///not-a-banner"}]},
          {"type_id":1,"type_label":"活动公告","list":[
            {"ann_id":810,"title":"Activity","subtitle":"First<br />event","login_alert":1,"start_time":"2026-12-01 12:00:00","end_time":"2026-12-29 04:00:00","banner":"https://sdk-webstatic.mihoyo.com/banner.jpg"},
            {"ann_id":810,"title":"Duplicate","start_time":"2026-12-01 12:00:00","end_time":"2026-12-29 04:00:00"},
            {"ann_id":888,"title":"Expired","start_time":"2026-12-20 12:00:00","end_time":"2026-12-25 04:00:00"},
            {"ann_id":889,"title":"Malformed","start_time":"today","end_time":"2027-01-31 04:00:00"}]},
          {"type_id":2,"type_label":"游戏公告","list":[
            {"ann_id":2,"title":"Patch notes","start_time":"2026-12-01 00:00:00","end_time":"2027-01-30 08:00:00","banner":"https://sdk.hoyoverse.com.evil.invalid/a.png"}]},
          {"type_id":99,"type_label":"Unknown","list":[
            {"ann_id":999,"title":"Unrelated","start_time":"2026-12-01 00:00:00","end_time":"2027-01-30 08:00:00"}]}]}}
        """;

    private const string Content = """
        {"retcode":0,"data":{"list":[{"ann_id":810,"content":"<p>Details</p>"},{"ann_id":null,"content":false}]}}
        """;

    private readonly string cache = Path.Combine(Path.GetTempPath(), "hutao-feed-test-" + Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void Cleanup()
    {
        if (Directory.Exists(cache))
        {
            Directory.Delete(cache, true);
        }
    }

    [TestMethod]
    public void PublicNoticesUseTypeIdsAndServerOffsetAndIgnoreLoginAlerts()
    {
        using JsonDocument json = JsonDocument.Parse(Notices);
        List<GameNotice> items = PublicGameData.ReadNotices(json.RootElement, Now);
        CollectionAssert.AreEqual(new[] { 26, 1, 2 }, items.Select(n => n.Category).ToArray());
        Assert.AreEqual("First event", items[1].Subtitle);
        Assert.AreEqual(new DateTimeOffset(2026, 12, 28, 20, 0, 0, TimeSpan.Zero), items[1].End);
        Assert.AreEqual(TimeSpan.FromHours(8), items[1].End.Offset);
        Assert.AreEqual("https://sdk-webstatic.mihoyo.com/banner.jpg", items[1].Banner);
        Assert.AreEqual("", items[0].Banner);
        Assert.AreEqual("", items[2].Banner);
        Assert.AreEqual(0, PublicGameData.ReadNotices(json.RootElement, Now + (40 * 86400L)).Count);
    }

    [TestMethod]
    public async Task PublicNoticesKeepListOnFailedDetailsAndNeverSendAnAccount()
    {
        Stub handler = new() { Body = Notices };
        using PublicFeedClient client = new(handler, new Clock());
        Assert.AreEqual(3, (await client.GetNoticesAsync("../../../", "cn_qd01", cache, default)).Count);
        Assert.AreEqual("hk4e-ann-api.mihoyo.com", handler.Last!.Host);
        StringAssert.Contains(handler.Last.Query, "lang=zh-cn");
        StringAssert.Contains(handler.Last.Query, "region=cn_qd01&level=55&uid=100000000");
        handler.Body = Content;
        Assert.AreEqual(810, (await client.GetContentsAsync("en-us", "os_usa", cache, default)).Single().Id);
        Assert.AreEqual("sg-hk4e-api.hoyoverse.com", handler.Last!.Host);
        StringAssert.Contains(handler.Last.Query, "region=os_usa");
        handler.Body = "<html>maintenance</html>";
        Assert.AreEqual(0, (await client.GetContentsAsync("zh-cn", "cn_qd01", cache, default)).Count);
        string file = Path.Combine(cache, "Calendar", "news-List-cn_qd01-zh-cn.json");
        File.SetLastWriteTimeUtc(file, Clock.Utc.AddDays(-1));
        handler.Body = """{"retcode":-1,"data":null}""";
        Assert.AreEqual(3, (await client.GetNoticesAsync("zh-cn", "cn_qd01", cache, default)).Count);
        Assert.AreEqual(Notices, await File.ReadAllTextAsync(file));
        File.SetLastWriteTimeUtc(file, Clock.Utc.AddDays(-4));
        Assert.AreEqual(0, (await client.GetNoticesAsync("zh-cn", "cn_qd01", cache, default)).Count);
        Assert.AreEqual(0, (await client.GetNoticesAsync("en-us", "../?uid=42", cache, default)).Count);
        StringAssert.Contains(handler.Last.Query, "region=cn_gf01");
    }

    [TestMethod]
    public async Task PublicNoticesUseSameRegionAlternateOnceAndReuseItsCache()
    {
        Stub handler = new() { Body = Notices, FailHost = "hk4e-ann-api.mihoyo.com" };
        using PublicFeedClient client = new(handler, new Clock());
        Assert.AreEqual(3, (await client.GetNoticesAsync("en-us", "cn_qd01", cache, default)).Count);
        Assert.AreEqual(2, handler.Requests.Count);
        Assert.AreEqual("hk4e-ann-api.mihoyo.com", handler.Requests[0].Host);
        Assert.AreEqual("hk4e-api.mihoyo.com", handler.Requests[1].Host);
        Assert.AreEqual(handler.Requests[0].PathAndQuery, handler.Requests[1].PathAndQuery);
        StringAssert.Contains(handler.Requests[1].Query, "region=cn_qd01");
        // This test uses a fixed clock, while the OS timestamps writes with real time.
        File.SetLastWriteTimeUtc(Path.Combine(cache, "Calendar", "news-List-cn_qd01-zh-cn.json"), Clock.Utc);
        Assert.AreEqual(3, (await client.GetNoticesAsync("zh-cn", "cn_qd01", cache, default)).Count);
        Assert.AreEqual(2, handler.Requests.Count);

        handler.Requests.Clear();
        handler.FailHost = "sg-hk4e-api.hoyoverse.com";
        handler.Body = Content;
        Assert.AreEqual(810, (await client.GetContentsAsync("ja-jp", "os_asia", cache, default)).Single().Id);
        Assert.AreEqual(2, handler.Requests.Count);
        Assert.AreEqual("sg-hk4e-api.hoyolab.com", handler.Requests[1].Host);
        Assert.AreEqual(handler.Requests[0].PathAndQuery, handler.Requests[1].PathAndQuery);
        StringAssert.Contains(handler.Requests[1].Query, "lang=ja-jp");
        StringAssert.Contains(handler.Requests[1].Query, "region=os_asia");
    }

    [TestMethod]
    public async Task PublicNewsRejectsInvalidMirrorsAndPrefersFreshDataToStaleCache()
    {
        Stub handler = new() { Body = Notices };
        using PublicFeedClient client = new(handler, new Clock());
        Assert.AreEqual(3, (await client.GetNoticesAsync("zh-cn", "cn_gf01", cache, default)).Count);
        Assert.AreEqual(1, handler.Requests.Count);
        string file = Path.Combine(cache, "Calendar", "news-List-cn_gf01-zh-cn.json");
        File.SetLastWriteTimeUtc(file, Clock.Utc.AddDays(-1));
        handler.Body = "<html>offline</html>";
        Assert.AreEqual(3, (await client.GetNoticesAsync("zh-cn", "cn_gf01", cache, default)).Count);
        Assert.AreEqual(3, handler.Requests.Count);
        Assert.AreEqual(Notices, await File.ReadAllTextAsync(file));

        handler.FailHost = "hk4e-ann-api.mihoyo.com";
        handler.Body = Notices.Replace("Activity", "Fresh banner", StringComparison.Ordinal);
        List<GameNotice> updated = await client.GetNoticesAsync("zh-cn", "cn_gf01", cache, default);
        Assert.AreEqual("Fresh banner", updated.Single(row => row.Id == 810).Title);
        Assert.AreEqual(5, handler.Requests.Count);
        Assert.AreEqual(handler.Body, await File.ReadAllTextAsync(file));
    }

    [TestMethod]
    public async Task PublicRewardPreviewIsAnonymousRegionSpecificAndNeverRenumbersMissingDays()
    {
        const string good = """{"name":"Mora","icon":"https://webstatic.mihoyo.com/mora.png","cnt":3000}""";
        static string Monthly(int month, string item) =>
            "{\"retcode\":0,\"data\":{\"month\":" + month + ",\"awards\":[" + string.Join(",", Enumerable.Repeat(item, 31)) + "]}}";
        Stub handler = new() { Body = Monthly(12, good) };
        using PublicFeedClient client = new(handler, new Clock());
        List<DailyReward> rewards = await client.GetRewardPreviewAsync("en-us", false, cache, default);
        Assert.AreEqual(31, rewards.Count);
        Assert.AreEqual(3000, rewards[30].Count);
        Assert.AreEqual("api-takumi.mihoyo.com", handler.Last!.Host);
        Assert.IsTrue(handler.SignGame);
        handler.Body = Monthly(12, good.Replace("webstatic.mihoyo.com", "outside.invalid", StringComparison.Ordinal));
        Assert.AreEqual(0, (await client.GetRewardPreviewAsync("en-us", true, cache, default)).Count);
        Assert.AreEqual("sg-hk4e-api.hoyoverse.com", handler.Last!.Host);
        handler.Body = Monthly(11, good);
        Assert.AreEqual(0, (await client.GetRewardPreviewAsync("en-us", true, cache, default)).Count);
        handler.Body = Monthly(12, good.Replace("3000", "0", StringComparison.Ordinal));
        Assert.AreEqual(0, (await client.GetRewardPreviewAsync("en-us", true, cache, default)).Count);
        Assert.AreEqual(1, PublicGameData.RewardMonth(new DateTimeOffset(2026, 12, 31, 16, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds()).Month);
    }

    [TestMethod]
    public void PublicWikiReadsOnlyStructuredRecommendations()
    {
        string text = """
            <!--
            |毕业武器={{图标|武器|示例}}
            -->
            |毕业武器={{图标|武器|终末嗟叹之诗}}
            |可选武器1={{图标|武器|西风猎弓}}
            |可选武器2={{图标|武器|西风猎弓}}
            |圣遗物1={{图标|圣遗物|烬城勇者绘卷|||4件套}}
            |圣遗物描述1={{图标|圣遗物|非推荐}}
            |辅助角色=伊法、刻晴、<script>
            |毕业武器2={{图标|武器|https://invalid}}
            """;
        using JsonDocument json = JsonDocument.Parse(Page("欧洛伦/攻略", text));
        CollectionAssert.AreEqual(new[] { "终末嗟叹之诗", "西风猎弓", "烬城勇者绘卷", "伊法", "刻晴" },
            PublicWikiData.ReadGuide(json.RootElement, "欧洛伦/攻略", true).Select(n => n.Name).ToArray());
        Assert.AreEqual(0, PublicWikiData.ReadGuide(json.RootElement, "胡桃/攻略", true).Count);
        using JsonDocument weapon = JsonDocument.Parse(Page("西风猎弓",
            "|角色推荐={{角色推荐|{{图标/角色|欧洛伦|4}}{{图标/角色|夜兰|5}}|说明中另提{{图标/角色|安柏|4}}。}}"));
        CollectionAssert.AreEqual(new[] { "欧洛伦", "夜兰" },
            PublicWikiData.ReadGuide(weapon.RootElement, "西风猎弓", false).Select(n => n.Name).ToArray());
    }

    [TestMethod]
    public void PublicWikiMatchesBothSidesOfTeamLinksAndRejectsSandboxes()
    {
        using JsonDocument json = JsonDocument.Parse("""
            {"query":{"results":{
                "1":{"fulltext":"伊法/攻略# a","printouts":{"主C角色":["伊法"],"辅助角色":["欧洛伦","芙宁娜"]}},
                "2":{"fulltext":"用户:测试/攻略# b","printouts":{"主C角色":["测试"],"辅助角色":["欧洛伦"]}},
                "3":{"fulltext":"欧洛伦/攻略# c","printouts":{"主C角色":["欧洛伦"],"辅助角色":["伊法","行秋"]}}
            }}}
            """);
        List<WikiTeam> teams = PublicWikiData.ReadTeams(json.RootElement, Now);
        CollectionAssert.AreEquivalent(new[] { "伊法", "行秋" }, PublicWikiData.Teammates(teams, "欧洛伦").ToArray());
    }

    [TestMethod]
    public async Task PublicWikiHandlesTlsFailureCachesAndCancelledSelection()
    {
        Stub handler = new() { Body = Page("胡桃/攻略", "|毕业武器={{图标|武器|护摩之杖}}") };
        using PublicFeedClient client = new(handler, new Clock());
        Assert.AreEqual(0, (await client.GetGuideAsync(true, 10000046, "a/b", cache, default)).Count);
        Assert.IsNull(handler.Last);
        Assert.AreEqual("护摩之杖", (await client.GetGuideAsync(true, 10000046, "胡桃", cache, default)).Single().Name);
        Assert.AreEqual("wiki.biligame.com", handler.Last!.Host);
        Assert.IsFalse(handler.SignGame);
        handler.TlsFailure = true;
        string file = Path.Combine(cache, "Wiki", "avatar-10000046.json");
        File.SetLastWriteTimeUtc(file, Clock.Utc.AddDays(-5));
        Assert.AreEqual(1, (await client.GetGuideAsync(true, 10000046, "胡桃", cache, default)).Count);
        Assert.AreEqual(0, (await client.GetGuideAsync(false, 13501, "护摩之杖", cache, default)).Count);
        await Assert.ThrowsAsync<OperationCanceledException>(() => client.GetTeamsAsync(cache, new CancellationToken(true)));
        File.SetLastWriteTimeUtc(file, Clock.Utc.AddDays(-32));
        Assert.AreEqual(0, (await client.GetGuideAsync(true, 10000046, "胡桃", cache, default)).Count);
    }

    [TestMethod]
    public void PublicWikiLocalizesOnlyExactGameIds()
    {
        using JsonDocument data = JsonDocument.Parse("""
            {"data":{"items":{"10000105":{"id":10000105,"name":"欧洛伦"},"123":{"id":127,"name":"Mismatch"},"987":{"id":987,"name":"invalid#link"}}}}
            """);
        KeyValuePair<uint, string> avatar = PublicWikiData.ReadNames(data.RootElement, Now).Single();
        Assert.AreEqual(10000105U, avatar.Key);
        Assert.AreEqual("欧洛伦", avatar.Value);
    }

    private static string Page(string title, string wikiText)
    {
        return JsonSerializer.Serialize(new
        {
            query = new
            {
                pages = new Dictionary<string, object>
                {
                    ["1"] = new { title, ns = 0, revisions = new[] { new Dictionary<string, string> { ["*"] = wikiText } } },
                },
            },
        });
    }

    private sealed class Clock : TimeProvider
    {
        internal static DateTime Utc => DateTimeOffset.FromUnixTimeSeconds(Now).UtcDateTime;

        public override DateTimeOffset GetUtcNow() => new(Utc);
    }

    private sealed class Stub : HttpMessageHandler
    {
        public Uri? Last { get; private set; }

        public string Body { get; set; } = string.Empty;

        public bool TlsFailure { get; set; }

        public string? FailHost { get; set; }

        public List<Uri> Requests { get; } = [];

        public bool SignGame { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Last = request.RequestUri;
            Assert.AreEqual(HttpMethod.Get, request.Method);
            Assert.IsNull(request.Content);
            Assert.IsNull(request.Headers.Authorization);
            Assert.IsFalse(request.Headers.Contains("Cookie"));
            SignGame = request.Headers.TryGetValues("x-rpc-signgame", out IEnumerable<string>? values) && values.Single() == "hk4e";
            Assert.AreEqual(SignGame ? 1 : 0, request.Headers.Count());
            Requests.Add(request.RequestUri!);
            if (TlsFailure || request.RequestUri!.Host == FailHost)
            {
                throw new HttpRequestException(HttpRequestError.SecureConnectionError, "Test TLS failure");
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Body) });
        }
    }
}
