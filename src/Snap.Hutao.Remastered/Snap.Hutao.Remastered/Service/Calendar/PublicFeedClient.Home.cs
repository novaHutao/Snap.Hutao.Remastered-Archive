// Licensed under the MIT license.

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Snap.Hutao.Remastered.Service.Calendar;

internal sealed partial class PublicFeedClient
{
    public Task<List<GameNotice>> GetNoticesAsync(string language, string region, string cacheRoot, CancellationToken token)
    {
        (string url, string alternate, string cache) = NewsEndpoint(language, region, cacheRoot, "List");
        return ReadAsync(url, cache, TimeSpan.FromMinutes(20), TimeSpan.FromDays(3), PublicGameData.ReadNotices, token, alternateUrl: alternate);
    }

    public Task<List<GameNoticeContent>> GetContentsAsync(string language, string region, string cacheRoot, CancellationToken token)
    {
        (string url, string alternate, string cache) = NewsEndpoint(language, region, cacheRoot, "Content");
        return ReadAsync(url, cache, TimeSpan.FromMinutes(20), TimeSpan.FromDays(3), PublicGameData.ReadContents, token, alternateUrl: alternate);
    }

    public Task<List<DailyReward>> GetRewardPreviewAsync(string language, bool overseas, string cacheRoot, CancellationToken token)
    {
        string lang = overseas ? Languages(language).Schedule : "zh-cn";
        string url = overseas
            ? $"https://sg-hk4e-api.hoyoverse.com/event/sol/home?lang={lang}&act_id=e202102251931481"
            : "https://api-takumi.mihoyo.com/event/luna/home?lang=zh-cn&act_id=e202311201442471";
        string server = overseas ? "os" : "cn";
        string month = PublicGameData.RewardMonth(clock.GetUtcNow().ToUnixTimeSeconds()).ToString("yyyyMM", System.Globalization.CultureInfo.InvariantCulture);
        return ReadAsync(url, Path.Combine(cacheRoot, "Calendar", $"rewards-{server}-{lang}-{month}.json"),
            TimeSpan.FromHours(12), TimeSpan.FromDays(31), PublicGameData.ReadRewards, token, signGame: true);
    }

    private static (string Url, string Alternate, string Cache) NewsEndpoint(string language, string region, string cacheRoot, string endpoint)
    {
        string server = region switch
        {
            "cn_qd01" or "os_usa" or "os_euro" or "os_asia" or "os_cht" => region,
            _ => "cn_gf01",
        };
        bool overseas = server.StartsWith("os_", StringComparison.Ordinal);
        string lang = overseas ? Languages(language).Schedule : "zh-cn";
        string host = overseas ? "sg-hk4e-api.hoyoverse.com" : "hk4e-ann-api.mihoyo.com";
        string alternate = overseas ? "sg-hk4e-api.hoyolab.com" : "hk4e-api.mihoyo.com";
        string biz = overseas ? "hk4e_global" : "hk4e_cn";
        // The game's public PC query needs the same fixed placeholder as ApiEndpoints.csv.
        // Without it the service returns an empty Event and Miliastra tab even with retcode 0.
        string path = $"/common/{biz}/announcement/api/getAnn{endpoint}?game=hk4e&game_biz={biz}&lang={lang}&bundle_id={biz}&platform=pc&region={server}&level=55&uid=100000000";
        return ($"https://{host}{path}", $"https://{alternate}{path}", Path.Combine(cacheRoot, "Calendar", $"news-{endpoint}-{server}-{lang}.json"));
    }
}
