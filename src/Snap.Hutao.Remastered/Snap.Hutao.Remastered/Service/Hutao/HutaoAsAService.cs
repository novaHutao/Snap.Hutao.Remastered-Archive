// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.Setting;
using Snap.Hutao.Remastered.Web.Hutao.PublicData;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Net.Http;
using Windows.Storage;
using HutaoAnnouncement = Snap.Hutao.Remastered.Web.Hutao.HutaoAsAService.Announcement;

namespace Snap.Hutao.Remastered.Service.Hutao;

[Service(ServiceLifetime.Scoped, typeof(IHutaoAsAService))]
public sealed partial class HutaoAsAService : IHutaoAsAService
{
    private const int AnnouncementDuration = 30;
    private const string DefaultNoticeLink = "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases";
    private static readonly string[] RemoteNoticeUrls =
    [
        "https://raw.githubusercontent.com/novaHutao/Snap.Hutao.Remastered-Archive/main/res/notices.json",
        "https://cdn.jsdelivr.net/gh/novaHutao/Snap.Hutao.Remastered-Archive@main/res/notices.json",
    ];

    private const long FallbackNoticeId = 900010301L;
    private const long FallbackNoticeUnixTime = 1798691400L; // 2026-12-31 12:30:00 UTC+8

    private const string PrimaryFallbackTitle = "Snap.Hutao.Remastered-Archive 维护说明";
    private const string PrimaryFallbackContent = "本版本为 Snap.Hutao.Remastered-Archive 独立维护版本，原神 7.3 期间可常规使用现有功能，后续版本将持续维护帧率解锁与公开统计能力。如需体验 Monochrom 精密单色重制版，可点击下方链接前往 GitHub Releases 页面下载。";

    private const string MonochromFallbackTitle = "Snap.Hutao.Remastered-Archive Monochrom 精密单色版说明";
    private const string MonochromFallbackContent = "本版本为 Snap.Hutao.Remastered-Archive 的 Monochrom 精密单色重制版，集成开源去遥测注入模块与独立帧率解锁驱动，原神 7.3 期间可常规使用现有功能。如需使用经典原版或查看历史版本，可点击下方链接前往 GitHub Releases 页面下载。";

    private readonly IServiceScopeFactory serviceScopeFactory;

    private ObservableCollection<HutaoAnnouncement>? announcements;
    private ICommand? dismissCommand;

    [GeneratedConstructor]
    public partial HutaoAsAService(IServiceProvider serviceProvider);

    public async ValueTask<ObservableCollection<HutaoAnnouncement>?> GetHutaoAnnouncementCollectionAsync(CancellationToken token = default)
    {
        if (announcements is null)
        {
            // Strong reference
            dismissCommand = new RelayCommand<HutaoAnnouncement>(DismissAnnouncement);

            bool isMonochromTrack = HutaoRuntime.Version.Major >= 1;
            string channel = isMonochromTrack ? "md3" : "primary";

            IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice> notices = await TryFetchRemoteNoticesAsync(channel, HutaoRuntime.Version, token).ConfigureAwait(false)
                ?? [isMonochromTrack
                    ? new PublicDataParsers.ParsedDownstreamNotice(FallbackNoticeId, FallbackNoticeUnixTime, MonochromFallbackTitle, MonochromFallbackContent, DefaultNoticeLink)
                    : new PublicDataParsers.ParsedDownstreamNotice(FallbackNoticeId, FallbackNoticeUnixTime, PrimaryFallbackTitle, PrimaryFallbackContent, DefaultNoticeLink)];

            ApplicationDataCompositeValue excludedIds = LocalSetting.Get<ApplicationDataCompositeValue>(SettingKeys.ExcludedAnnouncementIds, []);
            ObservableCollection<HutaoAnnouncement> collection = [];
            foreach (PublicDataParsers.ParsedDownstreamNotice notice in notices)
            {
                string noticeKey = notice.Id.ToString(CultureInfo.InvariantCulture);
                bool isDismissed = excludedIds.TryGetValue(noticeKey, out object? expireValue)
                    && expireValue is DateTimeOffset expireAt
                    && expireAt > DateTimeOffset.UtcNow;

                if (!isDismissed)
                {
                    collection.Add(new HutaoAnnouncement
                    {
                        Id = notice.Id,
                        Locale = "zh-CN",
                        LastUpdateTime = notice.UnixTime > 0 ? notice.UnixTime : FallbackNoticeUnixTime,
                        Title = notice.Title,
                        Content = notice.Content,
                        Severity = MapSeverity(notice.Severity),
                        Link = string.IsNullOrWhiteSpace(notice.Link) ? DefaultNoticeLink : notice.Link,
                        DismissCommand = dismissCommand,
                    });
                }
            }

            announcements = collection;
        }

        return announcements;
    }

    private static InfoBarSeverity MapSeverity(PublicDataParsers.DownstreamNoticeSeverity severity)
    {
        return severity switch
        {
            PublicDataParsers.DownstreamNoticeSeverity.Success => InfoBarSeverity.Success,
            PublicDataParsers.DownstreamNoticeSeverity.Warning => InfoBarSeverity.Warning,
            PublicDataParsers.DownstreamNoticeSeverity.Error => InfoBarSeverity.Error,
            _ => InfoBarSeverity.Informational,
        };
    }

    private static async ValueTask<IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice>?> TryFetchRemoteNoticesAsync(string channel, Version currentVersion, CancellationToken token)
    {
        using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(3) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"Snap.Hutao.Remastered-Archive/{HutaoRuntime.Version}");

        foreach (string url in RemoteNoticeUrls)
        {
            try
            {
                using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token);
                cts.CancelAfter(TimeSpan.FromSeconds(3));
                using HttpResponseMessage response = await client.GetAsync(url, cts.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    continue;
                }

                string json = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                if (PublicDataParsers.TryParseDownstreamNotices(json, channel, currentVersion, out IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice> parsed))
                {
                    return parsed;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
            {
            }
        }

        return null;
    }

    private void DismissAnnouncement(HutaoAnnouncement? announcement)
    {
        if (announcement is not null && announcements is not null)
        {
            ApplicationDataCompositeValue excludedIds = LocalSetting.Get<ApplicationDataCompositeValue>(SettingKeys.ExcludedAnnouncementIds, []);
            DateTimeOffset minTime = DateTimeOffset.UtcNow - TimeSpan.FromDays(AnnouncementDuration);

            foreach ((string key, object value) in excludedIds)
            {
                if (value is DateTimeOffset time && time < minTime)
                {
                    excludedIds.Remove(key);
                }
            }

            excludedIds.TryAdd($"{announcement.Id}", DateTimeOffset.UtcNow + TimeSpan.FromDays(AnnouncementDuration));
            LocalSetting.Set(SettingKeys.ExcludedAnnouncementIds, excludedIds);

            announcements.Remove(announcement);
        }
    }
}
