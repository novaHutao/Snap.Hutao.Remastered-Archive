// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Snap.Hutao.Remastered.Web.Hutao.PublicData;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Snap.Hutao.Remastered.Test.RuntimeBehavior;

[TestClass]
public sealed class PublicDataSourcesTest
{
    [TestMethod]
    public void TryParseYsHelperAbyss_ParsesSamplesRatesConstellationsAndTeams()
    {
        const string json = """
        {
          "now_version": 65,
          "top_own": "67431",
          "tips": "数据总结：总样本91032份，有效样本67431份。",
          "restart_times_avg": 1.5,
          "last_update": "2026-12-18 22:00",
          "history_list": [
            { "title": "v7.3(第一期)", "value": 65 },
            { "title": "v7.2(第一期)", "value": 64 }
          ],
          "has_list": [
            { "name": "砂糖", "star": 4, "avatar": "https://upload-bbs.mihoyo.com/game_record/genshin/character_icon/UI_AvatarIcon_Sucrose.png", "use": 12000, "own": 67431, "use_rate": 17.8, "own_rate": 100 }
          ],
          "result": [
            [
              {
                "list": [
                  {
                    "name": "玛薇卡",
                    "ename": "Mavuika",
                    "star": 5,
                    "use": 49206,
                    "own": 53868,
                    "use_rate": 91.3,
                    "own_rate": 79.9,
                    "c0_rate": 62.1,
                    "c1_rate": 7.3,
                    "c2_rate": 21.5,
                    "c3_rate": 2.5,
                    "c4_rate": 0.4,
                    "c5_rate": 0.1,
                    "c6_rate": 6.1,
                    "avatar": "https://cdn.example/mavuika.png"
                  }
                ]
              }
            ],
            [],
            [],
            [
              {
                "role": [
                  { "avatar": "https://cdn.example/mavuika.png", "star": 5 },
                  { "avatar": "https://upload-bbs.mihoyo.com/game_record/genshin/character_icon/UI_AvatarIcon_Sucrose.png", "star": 4 }
                ],
                "use": 10678,
                "up_use_num": 97,
                "down_use_num": 10581
              }
            ]
          ]
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParseYsHelperAbyss(json, out PublicDataParsers.ParsedYsHelperAbyss? parsed));
        Assert.IsNotNull(parsed);
        Assert.AreEqual(65, parsed.ScheduleId);
        Assert.AreEqual(64, parsed.PreviousScheduleId);
        Assert.AreEqual(91032, parsed.TotalSamples);
        Assert.AreEqual(67431, parsed.ValidSamples);
        Assert.AreEqual(1.5, parsed.RestartTimesAvg, 1e-6);
        Assert.AreEqual(2, parsed.Avatars.Count);
        Assert.AreEqual(1, parsed.Teams.Count);
        Assert.AreEqual(97, parsed.Teams[0].UpUseNum);
        Assert.AreEqual(10581, parsed.Teams[0].DownUseNum);

        PublicDataParsers.ParsedYsHelperAvatar mavuika = parsed.Avatars.Single(a => a.Name == "玛薇卡");
        Assert.AreEqual(0.913, mavuika.UseRate, 1e-6);
        Assert.AreEqual(0.799, mavuika.OwnRate, 1e-6);
        Assert.AreEqual(0.621, mavuika.ConstellationRates[0], 1e-6);
        Assert.AreEqual(0.061, mavuika.ConstellationRates[6], 1e-6);
        Assert.IsTrue(parsed.AvatarByUrl.ContainsKey("https://cdn.example/mavuika.png"));
    }

    [TestMethod]
    public void TryParseLelaerRoleAvg_AndReliquaryExpression_ParsesValidSetsAndSkipsPlaceholders()
    {
        const string json = """
        {
          "result": [
            {
              "role": "玛薇卡",
              "ename": "Mavuika",
              "role_sum": 5513917,
              "weapon": [
                { "name": "焚曜千阳", "rate": 52.8 },
                { "name": "狼的末路", "rate": 20.7 }
              ],
              "artifacts_set": [
                { "name": "黑曜秘典4", "rate": 96.4 },
                { "name": "黑曜秘典2+烬城勇者绘卷2", "rate": 1.6 },
                { "name": "暂无套装", "rate": 0.4 }
              ]
            }
          ]
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParseLelaerRoleAvg(json, out IReadOnlyList<PublicDataParsers.ParsedRoleAvgEntry> entries));
        Assert.AreEqual(1, entries.Count);
        Assert.AreEqual(5513917, entries[0].RoleSum);
        Assert.AreEqual(2, entries[0].Weapons.Count);
        Assert.AreEqual(0.528, entries[0].Weapons[0].Rate, 1e-6);

        IReadOnlyList<PublicDataParsers.ParsedReliquarySetPart> set4 = PublicDataParsers.ParseReliquarySetExpression("黑曜秘典4");
        Assert.AreEqual(1, set4.Count);
        Assert.AreEqual("黑曜秘典", set4[0].SetName);
        Assert.AreEqual(4, set4[0].Count);

        IReadOnlyList<PublicDataParsers.ParsedReliquarySetPart> set22 = PublicDataParsers.ParseReliquarySetExpression("黑曜秘典2+烬城勇者绘卷2");
        Assert.AreEqual(2, set22.Count);
        Assert.AreEqual("黑曜秘典", set22[0].SetName);
        Assert.AreEqual(2, set22[0].Count);
        Assert.AreEqual("烬城勇者绘卷", set22[1].SetName);
        Assert.AreEqual(2, set22[1].Count);

        Assert.AreEqual(0, PublicDataParsers.ParseReliquarySetExpression("暂无套装").Count);
        Assert.AreEqual(0, PublicDataParsers.ParseReliquarySetExpression("散搭").Count);
    }

    [TestMethod]
    public void TryParsePaimonMoeWish_ClampsWeaponPullsTo80AndIgnoresOutliers()
    {
        // Build an 86-element array (indices 0..85) where index 84 has noise (like real Paimon.moe weapon banner 400108)
        int[] pity = new int[86];
        pity[1] = 100;
        pity[65] = 4500;
        pity[80] = 50;
        pity[84] = 9; // Must be dropped for WeaponEvent (maxPullThreshold = 80)

        string pityJson = string.Join(',', pity);
        string json = $$"""
        {
          "pityCount": { "legendary": [{{pityJson}}] },
          "list": [
            { "name": "tighnari", "type": "character", "count": 9427 },
            { "name": "wolfs_gravestone", "type": "weapon", "count": 512 }
          ]
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParsePaimonMoeWish(json, 80, out PublicDataParsers.ParsedPaimonMoeWish? wish));
        Assert.IsNotNull(wish);
        Assert.AreEqual(4650L, wish.TotalValidPulls);
        Assert.IsTrue(wish.Distribution.All(d => d.Pull >= 1 && d.Pull <= 80));
        Assert.AreEqual(2, wish.Items.Count);
        Assert.AreEqual("tighnari", wish.Items[0].Slug);
        Assert.AreEqual(9427U, wish.Items[0].Count);
    }

    [TestMethod]
    public void ParsePaimonMoeBannerIds_ExtractsDescendingCategories()
    {
        const string js = "export const banners = { characters: [{id: 300109}, {id: 300110}], weapons: [{id: 400107}, {id: 400108}], chronicled: [{id: 500008}] };";
        PublicDataParsers.ParsedPaimonMoeBannerIds ids = PublicDataParsers.ParsePaimonMoeBannerIds(js);

        CollectionAssert.AreEqual(new[] { 300110, 300109 }, ids.CharacterBannerIds.ToArray());
        CollectionAssert.AreEqual(new[] { 400108, 400107 }, ids.WeaponBannerIds.ToArray());
        CollectionAssert.AreEqual(new[] { 500008 }, ids.ChronicledBannerIds.ToArray());
    }

    [TestMethod]
    public void TryParseLelaerGachaStats_ParsesRoleWeaponAndHybridBanners()
    {
        const string json = """
        {
          "roleList": [{ "version": "7.3上半", "start_time": "2026-12-16", "end_time": "2027-01-05", "content": { "安娜丝塔夏": 1101672, "达妮卡": 315218 } }],
          "weaponList": [{ "version": "7.3上半", "start_time": "2026-12-16", "end_time": "2027-01-05", "content": { "银昼": 277592 } }],
          "hybridList": [{ "version": "7.2混池", "start_time": "2026-11-24", "end_time": "2026-12-15", "content": { "希诺宁": 18014 } }]
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParseLelaerGachaStats(json, out PublicDataParsers.ParsedLelaerGachaStats? stats));
        Assert.IsNotNull(stats);
        Assert.AreEqual(1101672U, stats.RoleBanner!.ItemCounts["安娜丝塔夏"]);
        Assert.AreEqual(277592U, stats.WeaponBanner!.ItemCounts["银昼"]);
        Assert.AreEqual(18014U, stats.HybridBanner!.ItemCounts["希诺宁"]);
    }

    [TestMethod]
    public void TryParseHoYoPlayWallpaper_PrefersGenshinImpactOverOtherGames()
    {
        const string json = """
        {
          "retcode": 0,
          "data": {
            "game_info_list": [
              {
                "game": { "biz": "hyg_cn" },
                "backgrounds": [{ "background": { "url": "https://cdn.example/other.webp", "link": "" } }]
              },
              {
                "game": { "biz": "hk4e_cn" },
                "backgrounds": [{ "background": { "url": "https://cdn.example/genshin.webp", "link": "https://ys.mihoyo.com/" } }]
              }
            ]
          }
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParseHoYoPlayWallpaper(json, out PublicDataParsers.ParsedWallpaper? wp));
        Assert.IsNotNull(wp);
        Assert.AreEqual("https://cdn.example/genshin.webp", wp.Url);
        Assert.AreEqual("https://ys.mihoyo.com/", wp.SourceUrl);
    }

    [TestMethod]
    public void TryParseBingWallpaper_ExpandsRelativeUrl()
    {
        const string json = """
        {
          "images": [
            { "url": "/th?id=OHR.Test_ZH-CN.jpg", "copyright": "Test Photo", "copyrightlink": "https://www.bing.com/search?q=test" }
          ]
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParseBingWallpaper(json, out PublicDataParsers.ParsedWallpaper? wp));
        Assert.IsNotNull(wp);
        Assert.AreEqual("https://www.bing.com/th?id=OHR.Test_ZH-CN.jpg", wp.Url);
        Assert.AreEqual("Test Photo", wp.Author);
    }

    [TestMethod]
    public void TryParseEnneadYattaObcSignInAndGitHubRelease_ParseCorrectly()
    {
        const string enneadJson = """
        {
          "banners": [{ "id": 246, "name": "Character Event Wish", "version": "7.3", "start_time": 1797375600, "end_time": 1799143140, "characters": [{ "id": 10000149, "name": "Anastasya", "icon": "https://cdn.example/a.png", "element": "Cryo", "rarity": 5 }], "weapons": [] }],
          "events": [{ "id": 475, "name": "Stygian Onslaught", "description": "Desc", "type_name": "ActTypeHardChallenge", "start_time": 1797991200, "end_time": 1800907199, "rewards": [{ "id": 202, "name": "Mora", "icon": "https://cdn.example/m.png", "rarity": "3", "amount": 1000 }], "special_reward": { "id": 201, "name": "Primogem", "icon": "https://cdn.example/p.png", "rarity": "5", "amount": 450 } }],
          "challenges": []
        }
        """;
        Assert.IsTrue(PublicDataParsers.TryParseEnneadCalendar(enneadJson, out PublicDataParsers.ParsedEnneadCalendar? cal));
        Assert.AreEqual(1, cal!.Banners.Count);
        Assert.AreEqual(1, cal.Events.Count);
        Assert.AreEqual(201U, cal.Events[0].Rewards[0].Id);
        Assert.AreEqual(450, cal.Events[0].Rewards[0].Amount);

        const string yattaJson = """
        { "data": { "items": { "10000002": { "id": 10000002, "rank": 5, "name": "神里绫华", "icon": "UI_AvatarIcon_Ayaka", "birthday": [9, 28], "route": "Kamisato Ayaka" } } } }
        """;
        Assert.IsTrue(PublicDataParsers.TryParseYattaAvatars(yattaJson, out IReadOnlyList<PublicDataParsers.ParsedYattaAvatar> yAvatars));
        Assert.AreEqual(1, yAvatars.Count);
        Assert.AreEqual(9, yAvatars[0].BirthMonth);
        Assert.AreEqual(28, yAvatars[0].BirthDay);

        const string obcJson = """
        { "data": { "list": [{ "list": [{ "content_id": 510525, "title": "达妮卡", "alias_name": "" }] }] } }
        """;
        Assert.IsTrue(PublicDataParsers.TryFindObcContentId(obcJson, "达妮卡", out string? contentId));
        Assert.AreEqual("510525", contentId);

        const string signInJson = """
        { "data": { "month": 12, "awards": [{ "icon": "https://cdn.example/xp.png", "name": "冒险家的经验", "cnt": 3 }] } }
        """;
        Assert.IsTrue(PublicDataParsers.TryParseHoYoLabSignInHome(signInJson, out PublicDataParsers.ParsedSignInHome? signIn));
        Assert.AreEqual(12, signIn!.Month);
        Assert.AreEqual(1, signIn.Awards.Count);

        const string ghJson = """{ "tag_name": "0.1.3", "html_url": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/0.1.3" }""";
        Assert.IsTrue(PublicDataParsers.TryParseGitHubReleaseVersion(ghJson, out Version? version, out string? url));
        Assert.AreEqual(new Version(0, 1, 3), version);
        Assert.AreEqual("https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/0.1.3", url);
        Assert.AreEqual("UI_AvatarIcon_Sucrose", PublicDataParsers.ExtractAvatarIconKey("https://upload-bbs.mihoyo.com/game_record/genshin/character_icon/UI_AvatarIcon_Sucrose.png"));
    }

    [TestMethod]
    public void TryParseObcCalendarBirthdays_ExtractsChineseNamesAndDeduplicates()
    {
        const string obcJson = """
        {
          "retcode": 0,
          "data": {
            "list": [
              { "kind": "4", "title": "今天是提纳里的生日哦～", "start_time": "1798473600", "img_url": "https://uploadstatic.mihoyo.com/tighnari.png" },
              { "kind": "4", "title": "今天是提纳里的生日！", "start_time": "1766937600", "img_url": "" },
              { "kind": "4", "title": "今天是钟离的生日哦～", "start_time": "1798646400", "img_url": "https://uploadstatic.mihoyo.com/zhongli.png" },
              { "kind": "2", "title": "非生日条目", "start_time": "1798473600", "img_url": "" }
            ]
          }
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParseObcCalendarBirthdays(obcJson, out IReadOnlyList<PublicDataParsers.ParsedObcBirthday> list));
        Assert.AreEqual(2, list.Count);
        PublicDataParsers.ParsedObcBirthday tighnari = list.Single(b => b.Name == "提纳里");
        Assert.AreEqual(12, tighnari.BirthMonth);
        Assert.AreEqual(29, tighnari.BirthDay);
        Assert.AreEqual("https://uploadstatic.mihoyo.com/tighnari.png", tighnari.IconUrl);

        PublicDataParsers.ParsedObcBirthday zhongli = list.Single(b => b.Name == "钟离");
        Assert.AreEqual(12, zhongli.BirthMonth);
        Assert.AreEqual(31, zhongli.BirthDay);
    }

    [TestMethod]
    public void TryParseOfficialAnnCalendarItems_ClassifiesChineseWishesAndEvents()
    {
        const string annJson = """
        {
          "retcode": 0,
          "data": {
            "list": [
              {
                "type_id": 1,
                "list": [
                  { "ann_id": 22037, "subtitle": "「极夜初晓时」祈愿", "title": "「极夜初晓时」祈愿：「霜冕昭苏·安娜丝塔夏(冰)」概率UP！", "banner": "", "start_time": "2026-12-14 12:00:00", "end_time": "2027-01-05 17:59:00" },
                  { "ann_id": 22043, "subtitle": "「神铸赋形」祈愿", "title": "「神铸赋形」祈愿：「弓·银昼」概率UP！", "banner": "", "start_time": "2026-12-14 12:00:00", "end_time": "2027-01-05 17:59:00" },
                  { "ann_id": 22045, "subtitle": "「风之歌与花之名」", "title": "「风之歌与花之名」活动说明", "banner": "", "start_time": "2026-12-29 12:00:00", "end_time": "2027-01-18 03:59:59" },
                  { "ann_id": 22041, "subtitle": "「冒险助力礼包」", "title": "「冒险助力礼包」限时上架", "banner": "", "start_time": "2026-12-14 12:00:00", "end_time": "2026-12-30 23:59:59" }
                ]
              }
            ]
          }
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParseOfficialAnnCalendarItems(annJson, out IReadOnlyList<PublicDataParsers.ParsedAnnCalendarItem> items));
        Assert.AreEqual(4, items.Count);
        Assert.IsTrue(items[0].IsWishBanner && !items[0].IsWeaponWish);
        Assert.IsTrue(items[1].IsWishBanner && items[1].IsWeaponWish);
        Assert.IsTrue(!items[2].IsWishBanner && !items[2].IsShopOrMeta);
        Assert.IsTrue(items[3].IsShopOrMeta);
        Assert.IsTrue(items[2].EndUnix > items[2].StartUnix);
    }

    [TestMethod]
    public void TryParseGitHubLatestVersionForMajor_IsolatesPrimaryAndMd3Tracks()
    {
        const string releasesJson = """
        [
          { "tag_name": "0.1.3", "draft": false, "prerelease": false, "html_url": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/0.1.3" },
          { "tag_name": "1.0.999", "draft": true, "prerelease": false, "html_url": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/1.0.999" },
          { "tag_name": "1.0.200", "draft": false, "prerelease": true, "html_url": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/1.0.200" },
          { "tag_name": "1.0.1", "draft": false, "prerelease": false, "html_url": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/1.0.1" },
          { "tag_name": "1.0.0", "draft": false, "prerelease": false, "html_url": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/1.0.0" },
          { "tag_name": "0.1.2", "draft": false, "prerelease": false, "html_url": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/0.1.2" }
        ]
        """;

        Assert.IsTrue(PublicDataParsers.TryParseGitHubLatestVersionForMajor(releasesJson, 1, out Version? md3Version, out string? md3Url));
        Assert.AreEqual(new Version(1, 0, 1), md3Version);
        Assert.AreEqual("https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/1.0.1", md3Url);

        Assert.IsTrue(PublicDataParsers.TryParseGitHubLatestVersionForMajor(releasesJson, 0, out Version? primaryVersion, out string? primaryUrl));
        Assert.AreEqual(new Version(0, 1, 3), primaryVersion);
        Assert.AreEqual("https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/0.1.3", primaryUrl);
    }

    [TestMethod]
    public void TryParseGitHubAtomLatestVersionForMajor_ExtractsTrackVersion()
    {
        const string atomXml = """
        <feed xmlns="http://www.w3.org/2005/Atom">
          <entry><link rel="alternate" href="https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/0.1.3"/></entry>
          <entry><link rel="alternate" href="https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/1.0.1"/></entry>
          <entry><link rel="alternate" href="https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases/tag/1.0.0"/></entry>
        </feed>
        """;

        Assert.IsTrue(PublicDataParsers.TryParseGitHubAtomLatestVersionForMajor(atomXml, 1, out Version? md3Version));
        Assert.AreEqual(new Version(1, 0, 1), md3Version);

        Assert.IsTrue(PublicDataParsers.TryParseGitHubAtomLatestVersionForMajor(atomXml, 0, out Version? primaryVersion));
        Assert.AreEqual(new Version(0, 1, 3), primaryVersion);
    }

    [TestMethod]
    public void TryParseDownstreamNotice_SelectsPrimaryAndMd3Channels()
    {
        const string noticeJson = """
        {
          "primary": {
            "id": 900010301,
            "unixTime": 1798691400,
            "title": "Primary Title",
            "content": "Primary Content",
            "link": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases"
          },
          "md3": {
            "id": 900010302,
            "unixTime": 1798691500,
            "title": "MD3 Title",
            "content": "MD3 Content",
            "link": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases"
          }
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParseDownstreamNotice(noticeJson, "primary", out PublicDataParsers.ParsedDownstreamNotice primary));
        Assert.AreEqual(900010301L, primary.Id);
        Assert.AreEqual("Primary Title", primary.Title);

        Assert.IsTrue(PublicDataParsers.TryParseDownstreamNotice(noticeJson, "md3", out PublicDataParsers.ParsedDownstreamNotice md3));
        Assert.AreEqual(900010302L, md3.Id);
        Assert.AreEqual("MD3 Content", md3.Content);

        Assert.IsFalse(PublicDataParsers.TryParseDownstreamNotice(noticeJson, "unknown", out _));
    }

    [TestMethod]
    public void TryParseDownstreamNotices_SupportsItemsSeverityVersionRangeAndLegacyFallback()
    {
        const string upgradedJson = """
        {
          "primary": {
            "id": 900010301,
            "unixTime": 1798691400,
            "title": "Legacy Primary Notice",
            "content": "Legacy Content",
            "link": "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases"
          },
          "md3": {
            "id": 900010302,
            "unixTime": 1798691500,
            "title": "Legacy Fallback For Old Clients",
            "content": "Fallback content",
            "items": [
              {
                "id": 900010302,
                "unixTime": 1798691500,
                "title": "General Info",
                "content": "Applies to all 1.x",
                "severity": "Info"
              },
              {
                "id": 900010303,
                "unixTime": 1798692000,
                "title": "Upgrade Reminder",
                "content": "Only for 1.0.0 to 1.0.1",
                "severity": "Warning",
                "minVersion": "1.0.0",
                "maxVersion": "1.0.1"
              },
              {
                "id": 900010304,
                "unixTime": 1798692500,
                "title": "1.0.2 Hotfix Notice",
                "content": "Matches 1.0.2.102 inclusive",
                "severity": "Success",
                "minVersion": "1.0.2",
                "maxVersion": "1.0.2"
              }
            ]
          },
          "all": [
            {
              "id": 900010999,
              "unixTime": 1798693000,
              "title": "Global Alert",
              "content": "Shown on all tracks",
              "severity": "Error"
            }
          ]
        }
        """;

        // Legacy single-object channel + global "all" notice
        Assert.IsTrue(PublicDataParsers.TryParseDownstreamNotices(upgradedJson, "primary", new Version(0, 1, 3, 0), out IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice> primaryList));
        Assert.AreEqual(2, primaryList.Count);
        Assert.AreEqual(900010301L, primaryList[0].Id);
        Assert.AreEqual(PublicDataParsers.DownstreamNoticeSeverity.Informational, primaryList[0].Severity);
        Assert.AreEqual(900010999L, primaryList[1].Id);
        Assert.AreEqual(PublicDataParsers.DownstreamNoticeSeverity.Error, primaryList[1].Severity);

        // Version 1.0.1.101 receives General Info + Upgrade Reminder + Global Alert (excludes 1.0.2 notice)
        Assert.IsTrue(PublicDataParsers.TryParseDownstreamNotices(upgradedJson, "md3", new Version(1, 0, 1, 101), out IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice> v101List));
        CollectionAssert.AreEqual(new[] { 900010302L, 900010303L, 900010999L }, v101List.Select(static n => n.Id).ToArray());
        Assert.AreEqual(PublicDataParsers.DownstreamNoticeSeverity.Warning, v101List[1].Severity);

        // Version 1.0.2.102 receives General Info + 1.0.2 Hotfix Notice + Global Alert (excludes 1.0.0..1.0.1 notice)
        Assert.IsTrue(PublicDataParsers.TryParseDownstreamNotices(upgradedJson, "md3", new Version(1, 0, 2, 102), out IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice> v102List));
        CollectionAssert.AreEqual(new[] { 900010302L, 900010304L, 900010999L }, v102List.Select(static n => n.Id).ToArray());
        Assert.AreEqual(PublicDataParsers.DownstreamNoticeSeverity.Success, v102List[1].Severity);
    }

    [TestMethod]
    public void TryParseDownstreamNotices_SupportsFlatNoticesV2ScheduleScopeAndDisabled()
    {
        DateTimeOffset now = new(2027, 1, 2, 12, 0, 0, TimeSpan.Zero);
        const string json = """
        {
          "schemaVersion": 2,
          "notices": [
            { "id": 101, "enabled": true, "scope": "all", "severity": "warning", "unixTime": 1798700000, "title": "Global Warn", "content": "Maintenance", "link": "https://example.com" },
            { "id": 102, "enabled": true, "scope": "primary", "severity": "info", "unixTime": 1798700001, "title": "Primary Only", "content": "Hello", "link": "" },
            { "id": 103, "enabled": true, "scope": "md3", "severity": "success", "unixTime": 1798700002, "title": "MD3 Only", "content": "Hello MD3", "link": "" },
            { "id": 104, "enabled": false, "scope": "all", "severity": "error", "unixTime": 1798700003, "title": "Disabled", "content": "Hidden", "link": "" },
            { "id": 105, "enabled": true, "scope": "all", "severity": "error", "unixTime": 1798700004, "title": "Expired", "content": "Old", "endTime": "2027-01-01T00:00:00Z" },
            { "id": 106, "enabled": true, "scope": "all", "severity": "info", "unixTime": 1798700005, "title": "Future", "content": "Soon", "startTime": "2027-01-03T00:00:00Z" },
            { "id": 107, "enabled": true, "scope": "all", "severity": "error", "unixTime": 1798700006, "title": "Old Only", "content": "Upgrade", "maxVersion": "1.0.3.103" },
            { "id": 108, "enabled": true, "scope": "all", "severity": "info", "unixTime": 1798700007, "title": "New Only", "content": "New", "minVersion": "1.0.4.102" }
          ]
        }
        """;

        Assert.IsTrue(PublicDataParsers.TryParseDownstreamNotices(json, "md3", new Version(1, 0, 4, 102), now, out IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice> md3List));
        CollectionAssert.AreEqual(new[] { 101L, 103L, 108L }, md3List.Select(static n => n.Id).ToArray());
        Assert.AreEqual(PublicDataParsers.DownstreamNoticeSeverity.Warning, md3List[0].Severity);
        Assert.AreEqual(PublicDataParsers.DownstreamNoticeSeverity.Success, md3List[1].Severity);

        Assert.IsTrue(PublicDataParsers.TryParseDownstreamNotices(json, "primary", new Version(0, 1, 3, 1231), now, out IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice> oldPrimary));
        CollectionAssert.AreEqual(new[] { 101L, 102L, 107L }, oldPrimary.Select(static n => n.Id).ToArray());
    }
}
