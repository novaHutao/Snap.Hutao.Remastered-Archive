// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Controls;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.DataTransfer;
using Snap.Hutao.Remastered.Core.IO.Http.Loopback;
using Snap.Hutao.Remastered.Core.IO.Http.Proxy;
using Snap.Hutao.Remastered.Core.Logging;
using Snap.Hutao.Remastered.Factory.ContentDialog;
using Snap.Hutao.Remastered.Service;
using Snap.Hutao.Remastered.Service.Notification;
using Snap.Hutao.Remastered.Web.Hutao.Algolia;
using System.Runtime.InteropServices;
using Windows.System;

namespace Snap.Hutao.Remastered.ViewModel.Feedback;

[BindableCustomPropertyProvider]
[Service(ServiceLifetime.Scoped)]
public sealed partial class FeedbackViewModel : Abstraction.ViewModel
{
    private readonly IContentDialogFactory contentDialogFactory;
    private readonly IClipboardProvider clipboardProvider;
    private readonly ITaskContext taskContext;
    private readonly IMessenger messenger;

    [GeneratedConstructor]
    public partial FeedbackViewModel(IServiceProvider serviceProvider);

    public static HttpProxyUsingSystemProxy DynamicHttpProxy { get => HttpProxyUsingSystemProxy.Instance; }

    public partial RuntimeOptions RuntimeOptions { get; }

    public partial LoopbackSupport LoopbackSupport { get; }

    [ObservableProperty]
    public partial string? SearchText { get; set; }

    [ObservableProperty]
    public partial List<AlgoliaHit>? SearchResults { get; set; }

    [Command("NavigateToUriCommand")]
    private static async Task NavigateToUri(string? uri)
    {
        SentrySdk.AddBreadcrumb(BreadcrumbFactory2.CreateUI("Navigate to uri", "FeedbackViewModel.Command", [("uri", uri ?? "<null>")]));

        if (string.IsNullOrEmpty(uri))
        {
            return;
        }

        await Launcher.LaunchUriAsync(uri.ToUri());
    }

    [Command("SearchDocumentCommand")]
    private void SearchDocument(string? search)
    {
        // Localized headings plus common Chinese and English terms. The search
        // text stays on the PC, and links are fixed to this release's guide.
        const string guide = "https://github.com/novaHutao/Snap.Hutao.Remastered-Archive/blob/main/docs/SERVICES.md#";
        (string Title, string Anchor, string Keywords)[] pages =
        [
            (SH.ViewAnnouncementHeader, "home", "home notices announcements calendar 主页 公告 日历"),
            (SH.ViewLaunchGameHeader, "launch", "launcher path FPS 启动 游戏路径 帧率"),
            (SH.ViewGachaLogHeader, "wishes", "wish import export UIGF pulls 祈愿 抽卡 导入 导出"),
            (SH.ViewAchievementHeader, "achievements", "achievements 成就"),
            (SH.ViewDailyNoteHeader, "notes", "daily notes resin 实时便笺 树脂"),
            (SH.ViewAvatarPropertyHeader, "characters", "characters 角色"),
            (SH.ViewSpiralAbyssHeader, "abyss", "spiral abyss stats teams 深渊 深境螺旋 配队 使用率 统计"),
            (SH.ViewRoleCombatHeader, "theater", "imaginarium theater stats 幻想真境剧诗 剧诗 统计"),
            (SH.ViewCultivationHeader, "planning", "plan materials 养成 材料"),
            (SH.ViewWikiAvatarHeader, "wiki", "wiki guide characters 资料 攻略 角色"),
            (SH.ViewWikiWeaponHeader, "wiki", "wiki guide weapons 资料 攻略 武器"),
            (SH.ViewWikiMonsterHeader, "wiki", "wiki monsters 资料 怪物"),
            (SH.ViewSettingHeader, "settings", "settings language 设置 语言"),
            (SH.ViewStatsServiceGuide, "sources", "network data service 服务器 换源 接口"),
            (SH.ViewStatsLegacyTitle, "accounts", "login passport cloud 通行证 云端 登录"),
            (SH.ViewSettingHeader, "updates", "portable update 升级 更新 便携版"),
        ];
        SearchResults = string.IsNullOrWhiteSpace(search) ? null : [.. pages
            .Where(page => $"{page.Title} {page.Keywords}".Contains(search.Trim(), StringComparison.OrdinalIgnoreCase))
            .Select(page => new AlgoliaHit { Url = guide + page.Anchor, Hierarchy = new() { Lvl1 = SH.ViewPageFeedbackFeatureGuideHeader, Lvl2 = page.Title } })];
    }

    [Command("CopyDeviceIdCommand")]
    private async Task CopyDeviceIdAsync()
    {
        SentrySdk.AddBreadcrumb(BreadcrumbFactory.CreateUI("Copy device id", "FeedbackViewModel.Command"));

        try
        {
            await clipboardProvider.SetTextAsync(HutaoRuntime.DeviceId).ConfigureAwait(false);
            messenger.Send(InfoBarMessage.Success(SH.ViewModelSettingCopyDeviceIdSuccess));
        }
        catch (COMException ex)
        {
            messenger.Send(InfoBarMessage.Error(ex));
        }
    }

    [Command("EnableLoopbackCommand")]
    private async Task EnableLoopbackAsync()
    {
        SentrySdk.AddBreadcrumb(BreadcrumbFactory.CreateUI("Enable Loopback", "FeedbackViewModel.Command"));

        ContentDialogResult result = await contentDialogFactory
            .CreateForConfirmCancelAsync(SH.ViewDialogFeedbackEnableLoopbackTitle, SH.ViewDialogFeedbackEnableLoopbackContent)
            .ConfigureAwait(false);

        if (result is ContentDialogResult.Primary)
        {
            await taskContext.SwitchToMainThreadAsync();
            LoopbackSupport.EnableLoopback();
        }
    }
}