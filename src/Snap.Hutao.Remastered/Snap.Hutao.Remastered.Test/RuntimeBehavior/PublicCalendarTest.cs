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
public sealed class PublicCalendarTest
{
    private const long Now = 1798339200;
    private const string Schedule = """
        {"events":[
          {"id":475,"name":"幽境危战","start_time":1797991200,"end_time":1800907199,"rewards":[{"id":105006,"name":"启圣之尘","rarity":"5","amount":3,"icon":"file:///invalid"}]},
          {"id":476,"name":"Preview","start_time":0,"end_time":0},
          {"id":477,"name":"Soon","start_time":1798991200,"end_time":1800907199},
          {"id":478,"name":"Ended","start_time":1797991200,"end_time":1798339200}],
         "banners":[{"id":246,"version":"7.3","name":"Wish","start_time":1797991200,"end_time":1800907199,
           "characters":[{"id":10000149,"name":"安娜丝塔夏","rarity":5}],"weapons":[{"id":11501,"name":"Sword","rarity":5}]}],
         "challenges":[{"id":0,"name":"Abyss","start_time":1797364800,"end_time":1800043199},
                       {"id":0,"name":"Theater","start_time":1796097600,"end_time":1798775999}]}
        """;
    private const string Roster = """
        {"data":{"items":{
          "10000002":{"id":10000002,"rank":5,"name":"神里绫华","birthday":[9,28],"release":1626814800},
          "10000032":{"id":10000032,"rank":4,"name":"Bennett","birthday":[2,29],"release":1601251200},
          "10000005":{"id":10000005,"name":"Traveler","birthday":[1,1],"release":1601251200},
          "10000007-pyro":{"id":"10000007-pyro","name":"Traveler","birthday":[0,0],"release":1657659600},
          "10000008":{"id":10000008,"name":"Bad","birthday":[2,30],"release":1601251200},
          "10000009":{"id":10000009,"name":"Future","birthday":[1,1],"release":1800000000},
          "10000010":{"id":10000011,"name":"Mismatch","birthday":[1,1],"release":1601251200},
          "10000012":{"id":10000012,"name":"Missing","birthday":[null,1],"release":1601251200},
          "10000013":null}}}
        """;

    private readonly string cache = Path.Combine(Path.GetTempPath(), "HutaoCalendarTest", Guid.NewGuid().ToString("N"));

    [TestCleanup]
    public void CleanCache()
    {
        if (Directory.Exists(cache))
        {
            Directory.Delete(cache, recursive: true);
        }
    }

    [TestMethod]
    public void PublicScheduleSeparatesPreviewsAndRetainsBothChallenges()
    {
        using JsonDocument doc = JsonDocument.Parse(Schedule);
        List<PublicActivity> items = PublicCalendarData.ReadSchedule(doc.RootElement, Now);
        Assert.AreEqual(6, items.Count);
        Assert.AreEqual(5, items.Count(a => a.IsVisible(Now, false)));
        Assert.IsTrue(items[^1].IsVisible(Now, true));
        Assert.AreEqual("Preview", items[^1].Name);
        Assert.AreEqual("Soon", items[^2].Name);
        Assert.IsFalse(items.Any(a => a.Name == "Ended"));
        Assert.IsFalse(items.Any(a => a.IsVisible(1800907199, false)));
        Assert.AreEqual("Theater", items[0].Name);
        Assert.AreEqual("Abyss", items[1].Name);
        Assert.AreEqual(new PublicReward(105006, "启圣之尘", 5, 3), items.Single(a => a.Name == "幽境危战").Items.Single());
        PublicActivity wish = items.Single(a => a.IsWish);
        Assert.AreEqual("7.3", wish.Version);
        Assert.AreEqual(2, wish.Items.Count);
    }

    [TestMethod]
    public void PublicScheduleRejectsNonCalendarContentAndNonsensicalDates()
    {
        using JsonDocument doc = JsonDocument.Parse("""
            {"announcements":[{"title":"Do not show"}],"events":[null,7,{},{"name":"Missing dates","id":3},
             {"id":1,"name":"<script>","start_time":0,"end_time":0},
             {"id":2,"name":"A\nB","start_time":0,"end_time":0},
             {"id":3,"name":"Inverted","start_time":1800907199,"end_time":1798991200},
             {"id":4,"name":"Half","start_time":1797991200,"end_time":0},
             {"id":5,"name":"Invalid","start_time":1797991200,"end_time":9223372036854775807},
             {"id":6,"name":"Once","start_time":0,"end_time":0},
             {"id":6,"name":"Once","start_time":0,"end_time":0}],
             "banners":[{"id":7,"name":"No dates","start_time":0,"end_time":0}]}
            """);
        Assert.AreEqual("Once", PublicCalendarData.ReadSchedule(doc.RootElement, Now).Single().Name);
    }

    [TestMethod]
    public void PublicBirthdaysKeepLeapDaySkipUnreleasedAndMergeByAvatarId()
    {
        using JsonDocument doc = JsonDocument.Parse(Roster);
        List<PublicBirthday> online = PublicCalendarData.ReadBirthdays(doc.RootElement, Now);
        Assert.AreEqual(2, online.Count);
        Assert.AreEqual(new PublicBirthday(10000032, "Bennett", 2, 29, 4), online[1]);
        PublicBirthday localOnly = new(10000030, "钟离", 12, 31, 5);
        List<PublicBirthday> merged = PublicCalendarData.MergeBirthdays([localOnly, new(10000002, "Ayaka", 9, 29, 5)], online);
        Assert.AreEqual(3, merged.Count);
        Assert.AreEqual(28, merged.Single(b => b.Id == 10000002).Day);
        Assert.IsTrue(merged.Contains(localOnly));
        Assert.AreEqual(localOnly, PublicCalendarData.MergeBirthdays([localOnly], []).Single());
    }

    [TestMethod]
    public void PublicCalendarUsesServerMidnightOnLocalDateAndYearBoundaries()
    {
        DateTimeOffset now = new(2026, 12, 31, 18, 0, 0, TimeSpan.Zero);
        Assert.AreEqual(new DateTimeOffset(2027, 1, 1, 0, 0, 0, TimeSpan.FromHours(8)), PublicCalendarData.ServerDate(now, TimeSpan.FromHours(8)));
        Assert.AreEqual(new DateTimeOffset(2026, 12, 31, 0, 0, 0, TimeSpan.FromHours(-5)), PublicCalendarData.ServerDate(now, TimeSpan.FromHours(-5)));
    }

    [TestMethod]
    public async Task PublicCalendarIsAnonymousBoundedAndCachedByLocale()
    {
        StubHandler handler = new();
        using PublicFeedClient client = new(handler, new Clock());
        Assert.AreEqual(6, (await client.GetScheduleAsync("zh-cn", cache, default)).Count);
        File.SetLastWriteTimeUtc(Path.Combine(cache, "Calendar", "schedule-zh-cn.json"), Clock.Utc);
        Assert.AreEqual(6, (await client.GetScheduleAsync("zh-cn", cache, default)).Count);
        Assert.AreEqual(2, (await client.GetBirthdaysAsync("zh-cn", cache, default)).Count);
        Assert.AreEqual(2, (await client.GetBirthdaysAsync("ja-jp", cache, default)).Count);
        await client.GetScheduleAsync("../?uid=123", cache, default);
        CollectionAssert.AreEqual(new[]
        {
            "https://api.ennead.cc/mihoyo/genshin/calendar?lang=zh-cn",
            "https://gi.yatta.moe/api/v2/chs/avatar",
            "https://gi.yatta.moe/api/v2/jp/avatar",
            "https://api.ennead.cc/mihoyo/genshin/calendar?lang=en-us",
        }, handler.Requests);
        handler.Response = new string('x', 524289);
        Assert.AreEqual(0, (await client.GetScheduleAsync("de-de", cache, default)).Count);
        Assert.IsFalse(File.Exists(Path.Combine(cache, "Calendar", "schedule-de-de.json")));
    }

    [TestMethod]
    public async Task PublicCalendarRecoversFromCorruptionAndFallsBackOnlyWhileUsable()
    {
        StubHandler handler = new();
        using PublicFeedClient client = new(handler, new Clock());
        string file = Path.Combine(cache, "Calendar", "schedule-zh-cn.json");
        Directory.CreateDirectory(Path.GetDirectoryName(file)!);
        await File.WriteAllTextAsync(file, "{");
        File.SetLastWriteTimeUtc(file, Clock.Utc);
        Assert.AreEqual(6, (await client.GetScheduleAsync("zh-cn", cache, default)).Count);
        File.SetLastWriteTimeUtc(file, Clock.Utc.AddHours(-1));
        handler.Response = "<html>offline</html>";
        Assert.AreEqual(6, (await client.GetScheduleAsync("zh-cn", cache, default)).Count);
        handler.Response = "{}";
        Assert.AreEqual(6, (await client.GetScheduleAsync("zh-cn", cache, default)).Count);
        handler.Status = HttpStatusCode.ServiceUnavailable;
        Assert.AreEqual(6, (await client.GetScheduleAsync("zh-cn", cache, default)).Count);
        Assert.AreEqual(Schedule, await File.ReadAllTextAsync(file));
        File.SetLastWriteTimeUtc(file, Clock.Utc.AddDays(-2));
        Assert.AreEqual(0, (await client.GetScheduleAsync("zh-cn", cache, default)).Count);
        Assert.AreEqual(0, (await client.GetBirthdaysAsync("zh-cn", cache, default)).Count);
        Assert.AreEqual(6, handler.Requests.Count);
    }

    [TestMethod]
    public async Task PublicCalendarPropagatesNavigationCancellation()
    {
        StubHandler handler = new();
        using PublicFeedClient client = new(handler, new Clock());
        await Assert.ThrowsAsync<OperationCanceledException>(() => client.GetScheduleAsync("zh-cn", cache, new CancellationToken(true)));
        Assert.AreEqual(0, handler.Requests.Count);
    }

    private sealed class Clock : TimeProvider
    {
        internal static DateTime Utc => DateTimeOffset.FromUnixTimeSeconds(Now).UtcDateTime;

        public override DateTimeOffset GetUtcNow() => new(Utc);
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        public List<string> Requests { get; } = [];

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public string? Response { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.AreEqual(HttpMethod.Get, request.Method);
            Assert.IsNull(request.Content);
            Assert.IsFalse(request.Headers.Any());
            string url = request.RequestUri!.AbsoluteUri;
            Requests.Add(url);
            return Task.FromResult(new HttpResponseMessage(Status)
            {
                Content = new StringContent(Response ?? (url.EndsWith("/avatar", StringComparison.Ordinal) ? Roster : Schedule)),
            });
        }
    }
}
