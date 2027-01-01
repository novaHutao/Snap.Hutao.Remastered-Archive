// Licensed under the MIT license.

using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.Web.Endpoint.Hutao;
using Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss;
using System.IO;
using System.Net;
using System.Net.Http;

namespace Snap.Hutao.Remastered.Test.RuntimeBehavior;

[TestClass]
public sealed class PublicStatisticsTest
{
    private const string Summary = """
        {"ScheduleId":126,"RecordTotal":7,"SpiralAbyssTotal":6,"SpiralAbyssFullStar":2,"SpiralAbyssPassed":4,
         "SpiralAbyssStarTotal":167,"SpiralAbyssBattleTotal":79,"Timestamp":1798430700037}
        """;
    private const string Previous = """
        {"ScheduleId":125,"RecordTotal":0,"SpiralAbyssTotal":0,"SpiralAbyssFullStar":0,"SpiralAbyssPassed":0,
         "SpiralAbyssStarTotal":0,"SpiralAbyssBattleTotal":0,"Timestamp":0}
        """;
    private const string Ranks = """
        [{"Floor":12,"Ranks":[]},{"Floor":11,"Ranks":[{"Item":10000003,"Rate":0.5},{"Item":10000005,"Rate":1},
         {"Item":10000006,"Rate":1.2},{"Item":0,"Rate":1},{"Item":10000003,"Rate":0.1}]}]
        """;
    private const string Holding = """
        [{"AvatarId":10000003,"HoldingRate":0.75,"Constellations":[{"Item":1,"Rate":0.2},{"Item":0,"Rate":0.8},
         {"Item":2,"Rate":0},{"Item":3,"Rate":0},{"Item":4,"Rate":0},{"Item":5,"Rate":0},{"Item":6,"Rate":0}]},
         {"AvatarId":10000006,"HoldingRate":0.3,"Constellations":[]}]
        """;
    private const string Teams = """
        [{"Floor":12,"Up":[],"Down":[]},{"Floor":11,"Up":[{"Item":"10000003,10000005","Rate":3},
         {"Item":"10000003,10000003","Rate":1},{"Item":"10000003,10000004,10000005,10000006,10000007","Rate":3}],
         "Down":[{"Item":"10000005,bad","Rate":8},{"Item":"10000007","Rate":-1}]}]
        """;
    private static readonly DateTimeOffset Now = new(2026, 12, 28, 12, 0, 0, TimeSpan.FromHours(8));

    [TestMethod]
    public void PublicStatisticsFollowsServerResetAcrossYearBoundary()
    {
        DateTimeOffset reset = new(2026, 12, 15, 20, 0, 0, TimeSpan.Zero);
        Assert.AreEqual(125, PublicStatistics.Season(reset.AddTicks(-1)));
        Assert.AreEqual(126, PublicStatistics.Season(reset.ToOffset(TimeSpan.FromHours(-5))));
        Assert.AreEqual(127, PublicStatistics.Season(reset.AddMonths(1)));
        DateTimeOffset theater = new(2026, 12, 31, 20, 0, 0, TimeSpan.Zero);
        Assert.AreEqual(32, PublicStatistics.Season(theater.AddTicks(-1), true));
        Assert.AreEqual(33, PublicStatistics.Season(theater, true));
    }

    [TestMethod]
    public void PublicStatisticsRejectsWrongSeasonInvalidCountersAndBusinessErrors()
    {
        Assert.IsNull(PublicStatistics.ReadSummary(Json(Summary), 125, Now));
        Assert.IsNull(PublicStatistics.ReadSummary(Json(Summary.Replace(":167", ":230")), 126, Now));
        Assert.IsNull(PublicStatistics.ReadSummary(Json(Summary.Replace(":167", ":-1")), 126, Now));
        Assert.IsNull(PublicStatistics.ReadSummary(Json(Summary.Replace("1798430700037", "2147483647999")), 126, Now));
        Assert.IsNull(PublicStatistics.ReadSummary(Json("{}"), 126, Now));
        foreach (string body in new[] { """{"retcode":10,"data":{}}""", """{"code":10,"retcode":0,"data":{}}""", """{"data":{}}""", "null" })
        {
            Assert.AreEqual(JsonValueKind.Undefined, PublicStatistics.Payload(Json(body)).ValueKind);
        }

        Overview? empty = PublicStatistics.ReadSummary(Json(Previous), 125, Now);
        Assert.IsNotNull(empty);
        Assert.AreEqual("—", empty.SpiralAbyssStarAverage);
        Assert.AreEqual("—", empty.SpiralAbyssFullStarPercent);
        Assert.AreEqual("—", empty.SpiralAbyssPassedPercent);
        Assert.AreEqual("—", empty.SpiralAbyssBattleAverage);
        Assert.AreEqual("—", empty.RefreshTime);
    }

    [TestMethod]
    public async Task PublicStatisticsUsesAnonymousAggregateReadsAndClearsInvalidRows()
    {
        using Folder folder = new();
        Handler handler = new();
        using PublicFeedClient client = new(handler, new Clock());
        PublicReport<AbyssSample> result = await client.GetAbyssAsync(folder.Path, false, false, default);
        Assert.IsFalse(result.Cached);
        Assert.AreEqual(StatisticsProvider.Kirara, result.Provider);
        Assert.IsTrue(handler.Calls.All(uri => uri.GetLeftPart(UriPartial.Authority) == PublicServiceRoutes.Kirara));
        Assert.IsNotNull(result.Data);
        Assert.IsFalse(result.Data.Partial);
        Assert.AreEqual(5, handler.Calls.Count);
        Assert.AreEqual(6, result.Data.Summary.SpiralAbyssTotal);
        Assert.AreEqual(7, result.Data.Summary.RecordTotal);
        Assert.AreEqual(11, result.Data.Usage.Single().Floor);
        Assert.AreEqual(2, result.Data.Usage.Single().Rates.Count);
        Assert.AreEqual(0.5, result.Data.Usage.Single().Rates[10000003]);
        Assert.AreEqual(0.25, result.Data.Appearance.Single().Rates[10000003]);
        Assert.AreEqual(0.8, result.Data.Owners.Single().Value.Constellations[0]);
        Assert.AreEqual(0.2, result.Data.Owners.Single().Value.Constellations[1]);
        Assert.AreEqual(3, result.Data.Teams.Single().First.Single().Count);
        Assert.AreEqual(0, result.Data.Teams.Single().Second.Count);
        Assert.IsTrue(handler.Calls.All(uri => uri.Query == "?Last=False"));

        PublicReport<AbyssSample> last = await client.GetAbyssAsync(folder.Path, true, false, default);
        Assert.AreEqual(0, last.Data?.Summary.SpiralAbyssTotal);
        Assert.AreEqual(0, last.Data?.Usage.Count);
        Assert.AreEqual(7, handler.Calls.Count);
        Assert.AreEqual("?Last=True", handler.Calls.Last().Query);
    }

    [TestMethod]
    public async Task PublicStatisticsRetainsCompleteSnapshotsAndRetriesTransientFailures()
    {
        using Folder folder = new();
        Handler handler = new() { Fail = "HoldingRate" };
        Clock clock = new();
        using PublicFeedClient client = new(handler, clock);
        PublicReport<AbyssSample> partial = await client.GetAbyssAsync(folder.Path, false, false, default);
        Assert.IsTrue(partial.Data!.Partial);
        Assert.AreEqual(1, partial.Data.Teams.Count);
        Assert.IsFalse(File.Exists(folder.Abyss));
        handler.Fail = null;
        Assert.IsFalse((await client.GetAbyssAsync(folder.Path, false, false, default)).Data!.Partial);
        Assert.IsTrue(File.Exists(folder.Abyss));
        File.SetLastWriteTimeUtc(folder.Abyss, Now.UtcDateTime);
        Assert.IsTrue((await client.GetAbyssAsync(folder.Path, false, false, default)).Cached);
        Assert.AreEqual(15, handler.Calls.Count);
        handler.Fail = "Combination";
        PublicReport<AbyssSample> cached = await client.GetAbyssAsync(folder.Path, false, true, default);
        Assert.IsTrue(cached.Cached);
        Assert.IsFalse(cached.Data!.Partial);
        handler.Fail = "Overview";
        clock.Value = Now.AddHours(47);
        Assert.IsTrue((await client.GetAbyssAsync(folder.Path, false, false, default)).Cached);
        clock.Value = Now.AddHours(49);
        Assert.IsNull((await client.GetAbyssAsync(folder.Path, false, false, default)).Data);
        clock.Value = Now;
        await File.WriteAllTextAsync(folder.Abyss, "bad JSON");
        Assert.IsNull((await client.GetAbyssAsync(folder.Path, false, true, default)).Data);
        handler.Fail = null;
        Assert.IsNotNull((await client.GetAbyssAsync(folder.Path, false, false, default)).Data);
    }

    [TestMethod]
    public async Task PublicStatisticsRejectsAnOldSeasonDuringRolloverAndHonorsCancellation()
    {
        using Folder folder = new();
        Clock clock = new();
        Handler handler = new() { MidFlight = () => clock.Value = Now.AddMonths(1) };
        using PublicFeedClient client = new(handler, clock);
        Assert.IsNull((await client.GetAbyssAsync(folder.Path, false, false, default)).Data);
        Assert.IsFalse(File.Exists(folder.Abyss));
        Assert.IsNull((await client.GetAbyssAsync(folder.Path, false, false, default)).Data);
        using CancellationTokenSource cancel = new();
        cancel.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => client.GetAbyssAsync(folder.Path, false, false, cancel.Token));
    }

    [TestMethod]
    public async Task PublicStatisticsDifferentiatesEmptyAndUnavailableTheaterAndWishes()
    {
        using Folder folder = new();
        Handler handler = new();
        using PublicFeedClient client = new(handler, new Clock());
        Assert.AreEqual(0, (await client.GetTheaterAsync(folder.Path, false, true, default)).Data?.Records);
        Assert.AreEqual(0, (await client.GetWishStatisticsAsync(default)).Data?.AvatarEvent.Count);
        handler.Fail = "Statistics";
        Assert.IsNull((await client.GetTheaterAsync(folder.Path, true, true, default)).Data);
        Assert.IsNull((await client.GetWishStatisticsAsync(default)).Data);
        Assert.IsNull(PublicStatistics.ReadWishes(Json("{}")));
        var row = PublicStatistics.ReadWishes(Json("""
            {"Status":0,"PullsEnumerated":9,"AvatarEvent":[{"Item":10000005,"Count":6}],"AvatarEvent2":[],
             "WeaponEvent":[{"Item":12001,"Count":3}],"Chronicled":[]}
            """));
        Assert.AreEqual(3U, row!.WeaponEvent.Single().Count);
        var theater = PublicStatistics.ReadTheater(Json("""
            {"ScheduleId":32,"RecordTotal":2,"Timestamp":1798430700037,"BackupAvatarRates":[{"Item":10000003,"Rate":0.5}]}
            """), 32, Now);
        Assert.AreEqual(0.5, theater!.Rates[10000003]);
    }

    [TestMethod]
    public void PublicStatisticsAllowsOnlyStaticPngMirrorsAndRejectsOldHosts()
    {
        Assert.IsTrue(PublicServiceRoutes.Retired(new("https://homa.snaphutaorp.org/Statistics/Overview")));
        Assert.IsTrue(PublicServiceRoutes.Retired(new("https://api.HUTAORP.ORG./ip")));
        Assert.IsFalse(PublicServiceRoutes.Retired(new("https://hutaorp.org.example.com/path")));
        Assert.IsFalse(PublicServiceRoutes.Retired(new("https://www.mihoyo.com/?q=hutaorp.org")));
        string icon = "/static/raw/ItemIcon/UI_ItemIcon_106.png";
        Assert.IsTrue(PublicServiceRoutes.TryGetImageMirror(new(PublicServiceRoutes.Static + icon), out Uri mirror));
        Assert.AreEqual("https://htserver.wdg12.work" + icon, mirror.AbsoluteUri);
        foreach (string url in new[] { PublicServiceRoutes.Static + icon + "?uid=1", PublicServiceRoutes.Static + icon + "#1",
            PublicServiceRoutes.Static + "/static/raw/a/../b.png", PublicServiceRoutes.Static + "/static/raw/a/%2F.png",
            PublicServiceRoutes.Static + "/static/raw/a/1.dll", PublicServiceRoutes.Static + "/Passport/v2/Login",
            "https://old.example" + icon, "https://user@static-hutao.dakang233.com" + icon })
        {
            Assert.IsFalse(PublicServiceRoutes.TryGetImageMirror(new(url), out _), url);
        }
    }

    [TestMethod]
    public void PublicStatisticsOnlyAcceptsTrustedImagesAndKnownNumericIdentifiers()
    {
        const string sample = """
            {"retcode":0,"data":{"game_info_list":[{"game":{"biz":"hk4e_cn"},"backgrounds":[
              {"background":{"url":"https://launcher-webstatic.mihoyo.com/launcher-public/1.webp"}},
              {"background":{"url":"https://launcher-webstatic.mihoyo.com.example.org/launcher-public/2.png"}},
              {"background":{"url":"file:///C:/file.png"}},
              {"background":{"url":"https://launcher-webstatic.mihoyo.com/launcher-public/3.exe"}}]}]}}
            """;
        Assert.AreEqual(1, PublicFeedClient.ReadLauncher(Json(sample), 0).Count);
        Assert.AreEqual(0, PublicFeedClient.ReadBing(Json("""{"images":[{"url":"//evil.invalid/"}]}"""), 0).Count);
        Assert.AreEqual(1, PublicFeedClient.ReadBing(Json("""{"images":[{"url":"/th?id=OHR.Sample.jpg"}]}"""), 0).Count);
        Assert.AreEqual(77, PublicFeedClient.ReadIndex(Json("""{"retcode":0,"data":{"10000046":{"mys_strategy_id":77},"bad":{"mys_strategy_id":66}}}"""), 0).Single().Chinese);
        Assert.AreEqual(0.5, PublicFeedClient.ReadPairings(Json("""{"retcode":0,"data":[{"WeaponId":15401,"Avatars":[{"Item":10000003,"Rate":0.5}]}]}"""), false).Single().Avatars[10000003]);
    }

    [TestMethod]
    public void PublicServicesCheckOnlyTheMd3ReleaseWithAnUploadedFullArchive()
    {
        const string release = """
            {"html_url":"https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/2.0.0","tag_name":"2.0.0","draft":false,"prerelease":false,"assets":[{"name":"SHA256SUMS.txt","state":"uploaded","size":24},
             {"name":"Snap.Hutao.Remastered-Archive-2.0.0-Portable-Full-win-x64.zip","state":"uploaded","size":123}]}
            """;
        Assert.AreEqual(new Version(2, 0, 0), Md3Feed.Read(Json(release)));
        foreach (string invalid in new[] { "{}", "null", release.Replace("false", "true"), release.Replace("\"2.0.0\"", "\"v2.0.0\""),
            release.Replace("2.0.0", "0.1.3"), release.Replace("2.0.0", "1.0.0"), release.Replace("2.0.0", "2.0.0.101"),
            release.Replace("uploaded", "processing"), release.Replace("Full", "Update"), release.Replace("123}", "0}") })
        {
            Assert.IsNull(Md3Feed.Read(Json(invalid)));
        }
    }

    private const string Community = """
        {"code":200,"update":"深渊时间：2026-12-16起","last_update":"2026-12-18 22:00","top_own":80,
         "tips":"总样本91份，有效样本80份。","history_list":[{"value":65},{"value":64}],
         "result":[[{"list":[
           {"name":"甲","ename":"One","avatar":"https://invalid.example/1","use":30,"own":60,
            "c0_rate":80,"c1_rate":0,"c2_rate":15,"c3_rate":0,"c4_rate":0,"c5_rate":0,"c6_rate":5},
           {"name":"旅行者","ename":"Traveler","avatar":"local","use":8,"own":80},
           {"name":"bad","avatar":"invalid","own":50,"use":52},{"name":"甲","use":1,"own":20}]}],
           [],[],[{"role":[{"avatar":"https://invalid.example/1"},
             {"avatar":"https://upload-bbs.mihoyo.com/game_record/genshin/character_icon/UI_AvatarIcon_PlayerGirl.png"}],
             "up_use_num":4,"down_use_num":1,"use":5},
            {"role":[{"avatar":"missing"}],"up_use_num":1,"down_use_num":0,"use":1}]]}
        """;

    [TestMethod]
    public void PublicStatisticsMapsOnlyKnownTeamMembersAndValidAggregates()
    {
        CommunitySample report = PublicFeedClient.ReadCommunity(Json(Community), 126, Now)!;
        Assert.AreEqual(80, report.Count);
        Assert.AreEqual(64, report.PreviousId);
        Assert.AreEqual(2, report.Characters.Count);
        Assert.AreEqual(0.8, report.Characters[0].Constellations[0]);
        Assert.AreEqual(0.05, report.Characters[0].Constellations[6]);
        Assert.AreEqual(0, report.Characters[1].Constellations.Length);
        CommunityTeam team = report.Teams.Single();
        CollectionAssert.AreEqual(new[] { "甲", "旅行者" }, team.Members);
        Assert.AreEqual(4, team.First);
        Assert.AreEqual(1, team.Second);
        string bad = Community.Replace("c0_rate\":80", "c0_rate\":800").Replace("down_use_num\":1", "down_use_num\":2");
        CommunitySample malformed = PublicFeedClient.ReadCommunity(Json(bad), 126, Now)!;
        Assert.AreEqual(0, malformed.Characters[0].Constellations.Length);
        Assert.IsEmpty(malformed.Teams);
    }

    [TestMethod]
    public void PublicStatisticsRejectsWrongPeriodEmptyListsAndInconsistentCounts()
    {
        Assert.IsNull(PublicFeedClient.ReadCommunity(Json(Community), 125, Now));
        foreach (string invalid in new[]
        {
            "null", "[]", "{}", Community.Replace(":200", ":401"), Community.Replace("12-16", "12-15"),
            Community.Replace("12-18", "12-12"), Community.Replace("2026-12-18", "2027-12-18"),
            Community.Replace("有效样本80", "有效样本88"), Community.Replace("\"list\"", "\"missing\""),
        })
        {
            Assert.IsNull(PublicFeedClient.ReadCommunity(Json(invalid), 126, Now));
        }
    }

    [TestMethod]
    public async Task PublicStatisticsSelectsPublishedHistoryIdAndChecksReportedMonth()
    {
        using Folder folder = new();
        CommunityHandler handler = new();
        using PublicFeedClient client = new(handler, new Clock());
        CommunitySample? previous = (await client.GetCommunityAsync(folder.Path, true, false, default)).Data;
        Assert.AreEqual(125, previous?.Season);
        CollectionAssert.AreEqual(new[] { "?lang=zh-Hans", "?lang=zh-Hans&version=64" }, handler.Queries);
        string current = System.IO.Path.Combine(folder.Path, "PublicStatistics", "yshelper-126.json");
        string prior = System.IO.Path.Combine(folder.Path, "PublicStatistics", "yshelper-125.json");
        Assert.IsTrue(File.Exists(current) && File.Exists(prior));
        File.SetLastWriteTimeUtc(current, Now.UtcDateTime);
        File.Delete(prior);
        handler.RepeatCurrent = true;
        Assert.IsNull((await client.GetCommunityAsync(folder.Path, true, true, default)).Data);
        Assert.IsFalse(File.Exists(prior));
        Assert.AreEqual(3, handler.Queries.Count);
    }

    [TestMethod]
    public async Task PublicStatisticsKeepsPublicSourcesAndCachedPeriodsIndependent()
    {
        using Folder folder = new();
        Clock clock = new();
        CommunityHandler handler = new();
        using PublicFeedClient client = new(handler, clock);
        Assert.AreEqual(126, (await client.GetCommunityAsync(folder.Path, false, true, default)).Data?.Season);
        string current = System.IO.Path.Combine(folder.Path, "PublicStatistics", "yshelper-126.json");
        File.SetLastWriteTimeUtc(current, Now.UtcDateTime);
        Assert.IsFalse(File.Exists(folder.Abyss));
        handler.Fail = true;
        clock.Value = Now.AddHours(45);
        PublicReport<CommunitySample> offline = await client.GetCommunityAsync(folder.Path, false, true, default);
        Assert.IsTrue(offline.Cached);
        Assert.AreEqual(80, offline.Data!.Count);
        clock.Value = Now.AddHours(49);
        Assert.IsNull((await client.GetCommunityAsync(folder.Path, false, false, default)).Data);
    }

    [TestMethod]
    public async Task PublicStatistics403FallbackPreservesSampleBoundaries()
    {
        using Folder folder = new();
        Handler handler = new() { DifferentSamples = true, BlockOrigin = PublicServiceRoutes.Kirara };
        using PublicFeedClient client = new(handler, new Clock());
        PublicReport<AbyssSample> other = await client.GetAbyssAsync(folder.Path, false, true, default);
        Assert.AreEqual(StatisticsProvider.Extended, other.Provider);
        Assert.AreEqual(0.6, other.Data!.Usage.Single().Rates[10000003]);
        Assert.IsFalse(File.Exists(folder.Abyss));
        Assert.AreEqual(StatisticsProvider.Extended, (await client.GetWishStatisticsAsync(default)).Provider);
        Assert.AreEqual(StatisticsProvider.Extended, (await client.GetTheaterAsync(folder.Path, false, true, default)).Provider);
        handler.Calls.Clear();
        handler.BlockOrigin = PublicServiceRoutes.Api;
        PublicReport<AbyssSample> primary = await client.GetAbyssAsync(folder.Path, false, true, default);
        Assert.AreEqual(StatisticsProvider.Kirara, primary.Provider);
        Assert.AreEqual(0.5, primary.Data!.Usage.Single().Rates[10000003]);
        Assert.IsTrue(File.Exists(folder.Abyss));
        var wishes = await client.GetWishStatisticsAsync(default);
        Assert.AreEqual(StatisticsProvider.Kirara, wishes.Provider);
        Assert.AreEqual(4L, PublicStatistics.PullCount(wishes.Data!));
        var theater = await client.GetTheaterAsync(folder.Path, false, true, default);
        Assert.AreEqual(StatisticsProvider.Kirara, theater.Provider);
        Assert.AreEqual(21, theater.Data?.Records);
        Assert.IsTrue(handler.Calls.All(uri => uri.GetLeftPart(UriPartial.Authority) == PublicServiceRoutes.Kirara));
        Assert.AreEqual("", handler.Calls.Last().Query);
        handler.Calls.Clear();
        handler.BlockOrigin = null;
        Assert.IsNull((await client.GetTheaterAsync(folder.Path, true, true, default)).Data);
        Assert.AreEqual(PublicServiceRoutes.Api + "/RoleCombat/Statistics?Last=True", handler.Calls.Single().AbsoluteUri);
    }

    [TestMethod]
    public async Task PublicStatisticsPreviousTheaterUsesOnlyMatchingRecentSnapshot()
    {
        using Folder folder = new();
        Clock clock = new() { Value = new(2026, 12, 31, 19, 59, 0, TimeSpan.Zero) };
        Handler handler = new() { DifferentSamples = true };
        using PublicFeedClient client = new(handler, clock);
        Assert.AreEqual(32, (await client.GetTheaterAsync(folder.Path, false, true, default)).Data?.Schedule);
        string file = Path.Combine(folder.Path, "PublicStatistics", "kirara-theater-32.json");
        File.SetLastWriteTimeUtc(file, clock.Value.UtcDateTime);
        clock.Value = clock.Value.AddMinutes(2);
        handler.Calls.Clear();
        var prior = await client.GetTheaterAsync(folder.Path, true, false, default);
        Assert.AreEqual(32, prior.Data?.Schedule);
        Assert.IsTrue(prior.Cached);
        Assert.AreEqual(0, handler.Calls.Count);
        Assert.IsNull((await client.GetTheaterAsync(folder.Path, false, true, default)).Data);
        handler.Fail = "Statistics";
        clock.Value = clock.Value.AddDays(22);
        Assert.IsTrue((await client.GetTheaterAsync(folder.Path, true, true, default)).Cached);
        string valid = await File.ReadAllTextAsync(file);
        await File.WriteAllTextAsync(file, valid.Replace("1798430700037", "1795430700037"));
        File.SetLastWriteTimeUtc(file, Now.UtcDateTime);
        Assert.IsNull((await client.GetTheaterAsync(folder.Path, true, true, default)).Data);
        await File.WriteAllTextAsync(file, valid);
        File.SetLastWriteTimeUtc(file, Now.UtcDateTime);
        clock.Value = clock.Value.AddMonths(1);
        Assert.IsNull((await client.GetTheaterAsync(folder.Path, true, true, default)).Data);
    }

    private const string Banners = """
        export const banners = {
          characters: [
            {
              start: '2026-11-24 18:00:00',
              end: '2026-12-15 14:59:59',
            },
            // {
            //   start: '2026-11-24 18:00:00',
            // },
            {
              start: '2026-12-16 06:00:00',
              end: '2027-01-05 17:59:59',
            },
          ],
          weapons: [
            {
              start: '2026-12-16 06:00:00',
              end: '2027-01-05 17:59:59',
            },
          ],
          chronicled: [
            {
              start: '2026-04-16 06:00:00',
              end: '2026-05-05 17:59:59',
            },
          ],
        };
        """;

    private const string Tally = """
        {"time":"2026-12-28T02:00:00+00:00","total":{"all":100,"users":4,"legendary":2,"rare":11},
         "pityAverage":{"legendary":57.5},"median":{"legendary":65},"pullByDay":[
          {"day":"2026-12-16T23:00:00.000Z"},{"day":"2026-12-17T23:00:00.000Z"}]}
        """;

    [TestMethod]
    public void PublicStatisticsRejectsShiftedBannersAndImplausibleTallyTotals()
    {
        Assert.IsNull(PublicFeedClient.NormalizeBannerDirectory(Banners.Replace("start:", "other:")));
        Assert.IsNull(PublicFeedClient.NormalizeBannerDirectory(Banners.Replace("    {", "    ...other,")));
        Assert.IsNull(PublicFeedClient.NormalizeBannerDirectory(Banners.Replace("'2026-11-24 18:00:00'", "getDate()")));
        using JsonDocument shifted = JsonDocument.Parse(PublicFeedClient.NormalizeBannerDirectory(
            Banners.Replace("2026-12-15", "2026-12-21"))!);
        Assert.IsNull(PublicFeedClient.ReadBannerDirectory(shifted.RootElement));
        using JsonDocument valid = JsonDocument.Parse(PublicFeedClient.NormalizeBannerDirectory(Banners)!);
        var entries = PublicFeedClient.ReadBannerDirectory(valid.RootElement)!;
        Assert.AreEqual(300002, entries[1].Id);
        Assert.AreEqual(100L, PublicFeedClient.ReadWishTally(Json(Tally), entries[1], Now)?.Pulls);
        Assert.IsNull(PublicFeedClient.ReadWishTally(Json(Tally), entries[0], Now));
        foreach (string bad in new[] { Tally.Replace("100", "6"), Tally.Replace("57.5", "81"), Tally.Replace(":4,", ":-1,"),
            Tally.Replace("12-28", "12-30"), Tally.Replace("12-17", "12-15"), Tally.Replace("12-16", "11-16"), "{}" })
        {
            Assert.IsNull(PublicFeedClient.ReadWishTally(Json(bad), entries[2], Now));
        }
    }

    [TestMethod]
    public async Task PublicStatisticsWishTalliesUseOnlyPublicBannerIdsAndKeepOtherPoolsOnFailure()
    {
        using Folder folder = new();
        TallyHandler handler = new();
        Clock clock = new();
        using PublicFeedClient client = new(handler, clock);
        var current = await client.GetWishTalliesAsync(folder.Path, false, false, default);
        Assert.AreEqual(StatisticsProvider.Paimon, current.Provider);
        Assert.IsTrue(current.Data!.Partial);
        Assert.AreEqual(300002, current.Data.Rows.Single().Banner.Id);
        CollectionAssert.AreEqual(new[] { "?banner=300002", "?banner=400001" }, handler.Queries);
        handler.Queries.Clear();
        handler.IncludeWeapon = true;
        var complete = await client.GetWishTalliesAsync(folder.Path, false, true, default);
        Assert.IsFalse(complete.Data!.Partial);
        Assert.AreEqual(2, complete.Data.Rows.Count);
        handler.Queries.Clear();
        var previous = await client.GetWishTalliesAsync(folder.Path, true, true, default);
        Assert.AreEqual(300001, previous.Data!.Rows.Single().Banner.Id);
        CollectionAssert.AreEqual(new[] { "?banner=300001" }, handler.Queries);
        foreach (string file in Directory.GetFiles(Path.Combine(folder.Path, "PublicStatistics")))
        {
            File.SetLastWriteTimeUtc(file, Now.UtcDateTime);
            Assert.IsFalse((await File.ReadAllTextAsync(file)).Contains("export const", StringComparison.Ordinal));
        }

        handler.Offline = true;
        clock.Value = Now.AddHours(47);
        var offline = await client.GetWishTalliesAsync(folder.Path, false, true, default);
        Assert.IsTrue(offline.Cached);
        Assert.AreEqual(2, offline.Data!.Rows.Count);
        clock.Value = Now.AddHours(49);
        Assert.IsNull((await client.GetWishTalliesAsync(folder.Path, false, true, default)).Data);
        handler.Offline = false;
        handler.Queries.Clear();
        clock.Value = new(2027, 1, 5, 10, 0, 0, TimeSpan.Zero);
        Assert.AreEqual(0, (await client.GetWishTalliesAsync(folder.Path, false, true, default)).Data!.Rows.Count);
        Assert.AreEqual(0, handler.Queries.Count);
        using CancellationTokenSource cancel = new();
        cancel.Cancel();
        await Assert.ThrowsAsync<OperationCanceledException>(() => client.GetWishTalliesAsync(folder.Path, false, false, cancel.Token));
    }

    [TestMethod]
    public async Task PublicStatisticsTallyDirectoryUsesValidatedMirrorAfterBlockedOrMalformedResponse()
    {
        foreach (string issue in new[] { "blocked", "malformed", "wrong-date" })
        {
            using Folder folder = new();
            TallyHandler handler = new() { DirectoryFailure = issue, IncludeWeapon = true };
            using PublicFeedClient client = new(handler, new Clock());
            var snapshot = await client.GetWishTalliesAsync(folder.Path, false, true, default);
            Assert.AreEqual(2, snapshot.Data!.Rows.Count);
            Assert.AreEqual(1, handler.MirrorCalls);
            CollectionAssert.AreEqual(new[] { "?banner=300002", "?banner=400001" }, handler.Queries);
        }
    }

    private sealed class TallyHandler : HttpMessageHandler
    {
        public List<string> Queries { get; } = [];

        public bool Offline { get; set; }

        public bool IncludeWeapon { get; set; }

        public string? DirectoryFailure { get; init; }

        public int MirrorCalls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.AreEqual(HttpMethod.Get, request.Method);
            Assert.IsNull(request.Content);
            Assert.IsFalse(request.Headers.Any());
            Uri uri = request.RequestUri!;
            string text = Banners;
            if (uri.AbsoluteUri == "https://raw.githubusercontent.com/MadeBaruna/paimon-moe/main/src/data/banners.js")
            {
                if (DirectoryFailure == "blocked")
                {
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
                }

                if (DirectoryFailure == "malformed")
                {
                    text = "<html>Not available</html>";
                }

                if (DirectoryFailure == "wrong-date")
                {
                    text = Banners.Replace("2026-12-15", "2026-12-21");
                }
            }
            else if (uri.AbsoluteUri == "https://cdn.jsdelivr.net/gh/MadeBaruna/paimon-moe@main/src/data/banners.js")
            {
                Assert.IsTrue(Offline || DirectoryFailure is not null);
                MirrorCalls++;
            }
            else
            {
                Assert.AreEqual("https://api.paimon.moe/wish", uri.GetLeftPart(UriPartial.Path));
                Queries.Add(uri.Query);
                text = uri.Query switch
                {
                    "?banner=300002" => Tally,
                    "?banner=400001" => IncludeWeapon ? Tally : "<html>Service unavailable</html>",
                    "?banner=300001" => Tally.Replace("12-16", "11-24").Replace("12-17", "11-25"),
                    _ => throw new InvalidOperationException(),
                };
            }

            return Task.FromResult(new HttpResponseMessage(Offline ? HttpStatusCode.Forbidden : HttpStatusCode.OK)
            {
                Content = new StringContent(text),
            });
        }
    }

    private sealed class CommunityHandler : HttpMessageHandler
    {
        public List<string> Queries { get; } = [];

        public bool RepeatCurrent { get; set; }

        public bool Fail { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.AreEqual(HttpMethod.Get, request.Method);
            Assert.IsNull(request.Content);
            Assert.IsFalse(request.Headers.Any());
            Uri uri = request.RequestUri!;
            Assert.AreEqual("https://api.yshelper.com/ys/getAbyssRank.php", uri.GetLeftPart(UriPartial.Path));
            Queries.Add(uri.Query);
            string text = Fail ? "<html>" : !RepeatCurrent && uri.Query.EndsWith("version=64", StringComparison.Ordinal)
                ? Community.Replace("2026-12-", "2026-11-") : Community;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(text) });
        }
    }

    private static JsonElement Json(string value)
    {
        using JsonDocument document = JsonDocument.Parse(value);
        return document.RootElement.Clone();
    }

    private sealed class Clock : TimeProvider
    {
        public DateTimeOffset Value { get; set; } = Now;

        public override DateTimeOffset GetUtcNow() => Value;
    }

    private sealed class Folder : IDisposable
    {
        public string Path { get; } = Directory.CreateTempSubdirectory().FullName;

        public string Abyss => System.IO.Path.Combine(Path, "PublicStatistics", "kirara-abyss-126.json");

        public void Dispose() => Directory.Delete(Path, true);
    }

    private sealed class Handler : HttpMessageHandler
    {
        public List<Uri> Calls { get; } = [];

        public string? Fail { get; set; }

        public string? BlockOrigin { get; set; }

        public bool DifferentSamples { get; set; }

        public Action? MidFlight { get; init; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.AreEqual(HttpMethod.Get, request.Method);
            Assert.IsNull(request.Content);
            Assert.IsFalse(request.Headers.Any());
            Uri uri = request.RequestUri!;
            string origin = uri.GetLeftPart(UriPartial.Authority);
            Assert.IsTrue(origin is PublicServiceRoutes.Kirara or PublicServiceRoutes.Api);
            Calls.Add(uri);
            if (BlockOrigin == origin)
            {
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Forbidden));
            }

            if (Fail is not null && uri.AbsolutePath.Contains(Fail, StringComparison.Ordinal))
            {
                throw new HttpRequestException(HttpRequestError.SecureConnectionError, "Fixture");
            }

            string data = uri.AbsolutePath switch
            {
                "/Statistics/Overview" => uri.Query == "?Last=True" ? Previous : Summary,
                "/Statistics/Avatar/AttendanceRate" => Ranks.Replace(":0.5", ":0.25"),
                "/Statistics/Avatar/UtilizationRate" => Ranks,
                "/Statistics/Avatar/HoldingRate" => Holding,
                "/Statistics/Team/Combination" => Teams,
                "/RoleCombat/Statistics" => """{"ScheduleId":32,"RecordTotal":0,"Timestamp":0,"BackupAvatarRates":[]}""",
                "/GachaLog/Statistics/CurrentEventStatistics" => """{"Status":0,"AvatarEvent":[],"AvatarEvent2":[],"WeaponEvent":[],"Chronicled":[],"PullsEnumerated":0}""",
                _ => throw new InvalidOperationException(uri.AbsolutePath),
            };
            if (DifferentSamples)
            {
                if (uri.AbsolutePath == "/RoleCombat/Statistics")
                {
                    data = """{"ScheduleId":32,"RecordTotal":21,"Timestamp":1798430700037,"BackupAvatarRates":[{"Item":10000003,"Rate":0.5}]}""";
                }

                if (uri.AbsolutePath.StartsWith("/GachaLog/", StringComparison.Ordinal))
                {
                    data = """{"Status":0,"AvatarEvent":[{"Item":10000005,"Count":4}],"AvatarEvent2":[],"WeaponEvent":[],"Chronicled":[],"PullsEnumerated":15000000}""";
                }

                if (origin == PublicServiceRoutes.Api)
                {
                    data = data.Replace("0.5", "0.6");
                }
            }

            if (uri.AbsolutePath.EndsWith("HoldingRate", StringComparison.Ordinal))
            {
                MidFlight?.Invoke();
            }

            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent("{\"retcode\":0,\"data\":" + data + "}") });
        }
    }
}
