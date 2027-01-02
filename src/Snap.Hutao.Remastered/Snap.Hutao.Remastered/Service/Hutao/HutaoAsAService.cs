// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.Input;
using Microsoft.UI.Xaml.Controls;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.Setting;
using Snap.Hutao.Remastered.Web.Hutao.PublicData;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using Windows.Storage;
using HutaoAnnouncement = Snap.Hutao.Remastered.Web.Hutao.HutaoAsAService.Announcement;

namespace Snap.Hutao.Remastered.Service.Hutao;

[Service(ServiceLifetime.Scoped, typeof(IHutaoAsAService))]
public sealed partial class HutaoAsAService : IHutaoAsAService
{
    private const int AnnouncementDuration = 30;
    private const string CacheFileName = "notices-cache.json";
    private const string DefaultNoticeLink = "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/releases";
    private static readonly TimeSpan RefreshInterval = TimeSpan.FromHours(2);
    private static readonly string[] RemoteNoticeUrls =
    [
        "https://raw.githubusercontent.com/novaHutao/Snap.Hutao.Remastered-Archive/main/res/notices.json",
        "https://cdn.jsdelivr.net/gh/novaHutao/Snap.Hutao.Remastered-Archive@main/res/notices.json",
    ];

    private const long FallbackNoticeId = 900010301L;
    private const long FallbackNoticeUnixTime = 1798691400L; // 2026-12-31 12:30:00 UTC+8

    private const string PrimaryFallbackTitle = "Snap.Hutao.Remastered-Archive 维护说明";
    private const string PrimaryFallbackContent = "本版本为 Snap.Hutao.Remastered-Archive 独立维护版本，原神 7.3 期间可常规使用现有功能，后续版本将持续维护帧率解锁与公开统计能力。如需体验 Material Design 3 重制版，可点击下方链接前往 GitHub Releases 页面下载。";

    private const string Md3FallbackTitle = "Snap.Hutao.Remastered-Archive Material Design 3 说明";
    private const string Md3FallbackContent = "本版本为 Snap.Hutao.Remastered-Archive 的 Material Design 3 重制版，原神 7.3 期间可常规使用现有功能，后续版本将持续维护帧率解锁与公开统计能力。如需使用经典原版或查看历史版本，可点击下方链接前往 GitHub Releases 页面下载。";

    private readonly IServiceScopeFactory serviceScopeFactory;

    private ObservableCollection<HutaoAnnouncement>? announcements;
    private DateTimeOffset lastFetchUtc;
    private ICommand? dismissCommand;

    [GeneratedConstructor]
    public partial HutaoAsAService(IServiceProvider serviceProvider);

    public async ValueTask<ObservableCollection<HutaoAnnouncement>?> GetHutaoAnnouncementCollectionAsync(CancellationToken token = default)
    {
        DateTimeOffset nowUtc = DateTimeOffset.UtcNow;
        if (announcements is null || (nowUtc - lastFetchUtc) >= RefreshInterval)
        {
            // Strong reference
            dismissCommand ??= new RelayCommand<HutaoAnnouncement>(DismissAnnouncement);

            Version currentVersion = HutaoRuntime.Version;
            bool isMd3 = currentVersion.Major >= 1;
            string channel = isMd3 ? "md3" : "primary";

            IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice>? resolved = await TryFetchRemoteNoticesAsync(channel, currentVersion, nowUtc, token).ConfigureAwait(false);
            if (resolved is null)
            {
                resolved = TryLoadCachedNotices(channel, currentVersion, nowUtc);
            }

            if (resolved is null)
            {
                resolved =
                [
                    isMd3
                        ? new PublicDataParsers.ParsedDownstreamNotice(FallbackNoticeId, FallbackNoticeUnixTime, Md3FallbackTitle, Md3FallbackContent, DefaultNoticeLink, 0)
                        : new PublicDataParsers.ParsedDownstreamNotice(FallbackNoticeId, FallbackNoticeUnixTime, PrimaryFallbackTitle, PrimaryFallbackContent, DefaultNoticeLink, 0),
                ];
            }

            ApplicationDataCompositeValue excludedIds = LocalSetting.Get<ApplicationDataCompositeValue>(SettingKeys.ExcludedAnnouncementIds, []);
            ObservableCollection<HutaoAnnouncement> collection = [];

            foreach (PublicDataParsers.ParsedDownstreamNotice notice in resolved)
            {
                InfoBarSeverity severity = (InfoBarSeverity)Math.Clamp(notice.Severity, 0, 3);
                bool canDismiss = severity <= InfoBarSeverity.Success;
                string noticeKey = notice.Id.ToString(CultureInfo.InvariantCulture);

                bool isDismissed = canDismiss
                    && excludedIds.TryGetValue(noticeKey, out object? expireValue)
                    && expireValue is DateTimeOffset expireAt
                    && expireAt > nowUtc;

                if (isDismissed)
                {
                    continue;
                }

                collection.Add(new HutaoAnnouncement
                {
                    Id = notice.Id,
                    Locale = "zh-CN",
                    LastUpdateTime = notice.UnixTime > 0 ? notice.UnixTime : FallbackNoticeUnixTime,
                    Title = notice.Title,
                    Content = notice.Content,
                    Severity = severity,
                    Link = string.IsNullOrWhiteSpace(notice.Link) ? DefaultNoticeLink : notice.Link,
                    DismissCommand = dismissCommand,
                });
            }

            announcements = collection;
            lastFetchUtc = nowUtc;
        }

        return announcements;
    }

    private static async ValueTask<IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice>?> TryFetchRemoteNoticesAsync(
        string channel,
        Version currentVersion,
        DateTimeOffset nowUtc,
        CancellationToken token)
    {
        using HttpClient client = new() { Timeout = TimeSpan.FromSeconds(4) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"Snap.Hutao.Remastered-Archive/{currentVersion}");
        client.DefaultRequestHeaders.CacheControl = new CacheControlHeaderValue { NoCache = true };

        foreach (string url in RemoteNoticeUrls)
        {
            try
            {
                using CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(token);
                cts.CancelAfter(TimeSpan.FromSeconds(4));
                using HttpResponseMessage response = await client.GetAsync(url, cts.Token).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    continue;
                }

                string json = await response.Content.ReadAsStringAsync(cts.Token).ConfigureAwait(false);
                if (PublicDataParsers.TryParseDownstreamNotices(json, channel, currentVersion, nowUtc, out IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice> parsed))
                {
                    SaveCachedNotices(json);
                    return parsed;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException || !token.IsCancellationRequested)
            {
            }
        }

        return null;
    }

    private static IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice>? TryLoadCachedNotices(string channel, Version currentVersion, DateTimeOffset nowUtc)
    {
        try
        {
            string cachePath = GetCacheFilePath();
            if (!File.Exists(cachePath))
            {
                return null;
            }

            string json = File.ReadAllText(cachePath);
            if (PublicDataParsers.TryParseDownstreamNotices(json, channel, currentVersion, nowUtc, out IReadOnlyList<PublicDataParsers.ParsedDownstreamNotice> parsed))
            {
                return parsed;
            }
        }
        catch
        {
        }

        return null;
    }

    private static void SaveCachedNotices(string json)
    {
        try
        {
            string cachePath = GetCacheFilePath();
            string? dir = Path.GetDirectoryName(cachePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(cachePath, json);
        }
        catch
        {
        }
    }

    private static string GetCacheFilePath() => Path.Combine(HutaoRuntime.LocalCacheDirectory, CacheFileName);

    private void DismissAnnouncement(HutaoAnnouncement? announcement)
    {
        if (announcement is not null && announcement.CanDismiss && announcements is not null)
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
