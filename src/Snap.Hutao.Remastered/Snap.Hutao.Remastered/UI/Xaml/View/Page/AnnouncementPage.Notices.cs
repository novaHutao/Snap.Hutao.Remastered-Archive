// Licensed under the MIT license.

using Microsoft.UI.Xaml;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.Setting;
using Snap.Hutao.Remastered.Service.Announcement;
using System;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

namespace Snap.Hutao.Remastered.UI.Xaml.View.Page;

public sealed partial class AnnouncementPage
{
    private const string NoticeEdition = "md3";
    private const string NoticeDismissals = "Snap::Hutao::UI::Home::Notices::" + NoticeEdition;
    private HomeNotice? visibleNotice;
    private string? dismissedNotices;

    private async Task WatchHomeNoticesAsync(CancellationToken token)
    {
        string language = CultureInfo.CurrentUICulture.Name;
        string cache = HutaoRuntime.LocalCacheDirectory;
        var dispatcher = DispatcherQueue;
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        bool refresh = false;
        while (!token.IsCancellationRequested)
        {
            HomeNoticeFeed? feed = await HomeNoticeClient.Shared.ReadAsync(cache, refresh, token).ConfigureAwait(false);
            if (!dispatcher.TryEnqueue(() =>
            {
                if (!token.IsCancellationRequested)
                {
                    dismissedNotices ??= LocalSetting.Get(NoticeDismissals, string.Empty);
                    DisplayNotice(feed?.Select(NoticeEdition, language, DateTimeOffset.UtcNow, dismissedNotices));
                }
            }))
            {
                return;
            }

            // Re-evaluate start/end times locally, including when GitHub is unreachable.
            if (refresh)
            {
                await Task.Delay(TimeSpan.FromSeconds(30), token).ConfigureAwait(false);
            }

            refresh = true;
        }
    }

    private void DisplayNotice(HomeNotice? notice)
    {
        if (notice == visibleNotice)
        {
            return;
        }

        visibleNotice = notice;
        if (notice is null)
        {
            NoticePanel.Visibility = Visibility.Collapsed;
            return;
        }

        NoticeSymbol.Glyph = notice.Type switch
        {
            "celebration" => "\uE735",
            "update" => "\uE895",
            "warning" => "\uE7BA",
            _ => "\uE946",
        };
        NoticeText.Text = notice.Text;
        NoticeAction.Visibility = notice.Link is null ? Visibility.Collapsed : Visibility.Visible;
        NoticeAction.NavigateUri = notice.Link;
        NoticeAction.Content = notice.Button;
        NoticeClose.Visibility = notice.Dismissible ? Visibility.Visible : Visibility.Collapsed;
        NoticePanel.Visibility = Visibility.Visible;
    }

    private void OnDismissHomeNotice(object sender, RoutedEventArgs args)
    {
        if (visibleNotice is not { Dismissible: true } notice)
        {
            return;
        }

        dismissedNotices = HomeNoticeFeed.Remember(dismissedNotices ?? string.Empty, notice.Id);
        DisplayNotice(null);
        try
        {
            LocalSetting.Set(NoticeDismissals, dismissedNotices);
        }
        catch (Exception error) when (error is IOException or UnauthorizedAccessException)
        {
            // Keep the dismissal on this page even if the profile cannot be written.
        }
    }
}
