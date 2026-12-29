// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using Snap.Hutao.Remastered.Core.Setting;
using System.Collections.ObjectModel;
using System.Globalization;
using Windows.Storage;
using HutaoAnnouncement = Snap.Hutao.Remastered.Web.Hutao.HutaoAsAService.Announcement;

namespace Snap.Hutao.Remastered.Service.Hutao;

[Service(ServiceLifetime.Scoped, typeof(IHutaoAsAService))]
public sealed partial class HutaoAsAService : IHutaoAsAService
{
    private const int AnnouncementDuration = 30;
    private const long DownstreamNoticeId = 900010201L;
    private const long DownstreamNoticeUnixTime = 1798502400L; // 2026-12-29 08:00:00 UTC+8
    private const string DownstreamNoticeTitle = "Snap.Hutao.Remastered-Archive 维护说明";
    private const string DownstreamNoticeContent = "本版本为 Snap.Hutao.Remastered-Archive 独立维护版本。原神 7.3 期间可正常使用现有功能，7.4 及后续版本将持续维护帧率解锁与公开统计能力。";
    private const string DownstreamNoticeLink = "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases";

    private readonly IServiceScopeFactory serviceScopeFactory;

    private ObservableCollection<HutaoAnnouncement>? announcements;
    private ICommand? dismissCommand;

    [GeneratedConstructor]
    public partial HutaoAsAService(IServiceProvider serviceProvider);

    public ValueTask<ObservableCollection<HutaoAnnouncement>?> GetHutaoAnnouncementCollectionAsync(CancellationToken token = default)
    {
        if (announcements is null)
        {
            // Strong reference
            dismissCommand = new RelayCommand<HutaoAnnouncement>(DismissAnnouncement);

            ApplicationDataCompositeValue excludedIds = LocalSetting.Get<ApplicationDataCompositeValue>(SettingKeys.ExcludedAnnouncementIds, []);
            string noticeKey = DownstreamNoticeId.ToString(CultureInfo.InvariantCulture);
            bool isDismissed = excludedIds.TryGetValue(noticeKey, out object? expireValue)
                && expireValue is DateTimeOffset expireAt
                && expireAt > DateTimeOffset.UtcNow;

            ObservableCollection<HutaoAnnouncement> collection = [];
            if (!isDismissed)
            {
                collection.Add(new HutaoAnnouncement
                {
                    Id = DownstreamNoticeId,
                    Locale = "zh-CN",
                    LastUpdateTime = DownstreamNoticeUnixTime,
                    Title = DownstreamNoticeTitle,
                    Content = DownstreamNoticeContent,
                    Severity = InfoBarSeverity.Informational,
                    Link = DownstreamNoticeLink,
                    DismissCommand = dismissCommand,
                });
            }

            announcements = collection;
        }

        return ValueTask.FromResult<ObservableCollection<HutaoAnnouncement>?>(announcements);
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