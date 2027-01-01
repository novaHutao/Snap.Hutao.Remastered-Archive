// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.
// Copyright (c) Snap Hutao RP. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Common;
using CommunityToolkit.Mvvm.ComponentModel;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.DataTransfer;
using Snap.Hutao.Remastered.Core.DependencyInjection.Abstraction;
using Snap.Hutao.Remastered.Core.Logging;
using Snap.Hutao.Remastered.Core.Setting;
using Snap.Hutao.Remastered.Service;
using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.Service.Metadata;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction;
using Snap.Hutao.Remastered.Service.Notification;
using Snap.Hutao.Remastered.Service.User;
using Snap.Hutao.Remastered.UI.Xaml.Control.Card;
using Snap.Hutao.Remastered.UI.Xaml.View.Card;
using Snap.Hutao.Remastered.ViewModel.Calendar;
using Snap.Hutao.Remastered.Web;
using Snap.Hutao.Remastered.Web.Hoyolab.Bbs.Home;
using Snap.Hutao.Remastered.Web.Hoyolab.Hk4e.Common.Announcement;
using Snap.Hutao.Remastered.Web.Hoyolab.Takumi.Event.Miyolive;
using Snap.Hutao.Remastered.Web.Request.Builder;
using Snap.Hutao.Remastered.Web.Response;
using System.Collections.Immutable;
using System.IO;
using System.Net.Http;
using System.Text.RegularExpressions;

namespace Snap.Hutao.Remastered.ViewModel.Home;

[BindableCustomPropertyProvider]
[Service(ServiceLifetime.Scoped)]
public sealed partial class AnnouncementViewModel : Abstraction.ViewModel
{
    private readonly IServiceProvider serviceProvider;
    private readonly AppOptions appOptions;
    private readonly CultureOptions cultureOptions;
    private readonly ITaskContext taskContext;
    private readonly IMetadataService metadataService;

    [GeneratedConstructor]
    public partial AnnouncementViewModel(IServiceProvider serviceProvider);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(RedeemCodeItems))]
    [NotifyPropertyChangedFor(nameof(HasRedeemCodes))]
    public partial ImmutableArray<CodeWrapper> RedeemCodes { get; set; } = [];

    public bool HasRedeemCodes => !RedeemCodes.IsDefaultOrEmpty;

    // Keep immutable service results inside the view model; cross the WinRT
    // ItemsSource boundary with a reference-type list rather than a boxed struct.
    public List<CodeWrapper> RedeemCodeItems => RedeemCodes.IsDefaultOrEmpty ? [] : new(RedeemCodes);

    [ObservableProperty]
    public partial List<CardReference>? Cards { get; set; }

    [ObservableProperty]
    public partial ImmutableArray<HomeActivity> Activities { get; set; } = [];

    [ObservableProperty]
    public partial AnnouncementListWrapper Events { get; set; } = new() { TypeId = 1, TypeLabel = SH.ViewPageHomeEvents, List = [] };

    [ObservableProperty]
    public partial AnnouncementListWrapper GameNews { get; set; } = new() { TypeId = 2, TypeLabel = SH.ViewPageHomeGameNews, List = [] };

    [ObservableProperty]
    public partial AnnouncementListWrapper Miliastra { get; set; } = new() { TypeId = 26, TypeLabel = SH.ViewPageHomeMiliastra, List = [] };

    [ObservableProperty]
    public partial bool NewsUnavailable { get; set; }

    [GeneratedRegex("act_id=(.*?)&")]
    private static partial Regex ActIdExtractor { get; }

    protected override async ValueTask<bool> LoadOverrideAsync(CancellationToken token)
    {
        await taskContext.SwitchToMainThreadAsync();
        token.ThrowIfCancellationRequested();
        InitializeDashboard();
        LoadGameNewsAsync(token).SafeForget();

        bool hasMetadata = await metadataService.InitializeAsync().AsTask().WaitAsync(token).ConfigureAwait(false);
        token.ThrowIfCancellationRequested();

        // Optional content never holds the navigation lock or shows an offline banner.
        LoadOptionalContentAsync(hasMetadata, token).SafeForget();
        return true;
    }

    [Command("ReloadNewsCommand")]
    private Task ReloadNewsAsync() => LoadGameNewsAsync(CancellationToken);

    private async Task LoadGameNewsAsync(CancellationToken token)
    {
        await taskContext.SwitchToBackgroundAsync();
        token.ThrowIfCancellationRequested();
        string region = appOptions.Region.Value.Value;
        string language = cultureOptions.LanguageCode;
        string cache = HutaoRuntime.LocalCacheDirectory;
        PublicFeedClient client = PublicFeedClient.Shared;
        Task<List<GameNoticeContent>> details = client.GetContentsAsync(language, region, cache, token);
        List<GameNotice> notices = await client.GetNoticesAsync(language, region, cache, token).ConfigureAwait(false);
        if (token.IsCancellationRequested || XamlApplicationLifetime.Exiting || IsViewUnloaded.Value)
        {
            return;
        }

        // The service can reorder or omit sections. Join by type_id and ann_id, never by position.
        // A failed detail fetch must not hide banners, times or the other tabs.
        AnnouncementListWrapper events = Category(1, SH.ViewPageHomeEvents);
        AnnouncementListWrapper game = Category(2, SH.ViewPageHomeGameNews);
        AnnouncementListWrapper miliastra = Category(26, SH.ViewPageHomeMiliastra);
        await taskContext.SwitchToMainThreadAsync();
        if (token.IsCancellationRequested || XamlApplicationLifetime.Exiting || IsViewUnloaded.Value)
        {
            return;
        }

        Events = events;
        GameNews = game;
        Miliastra = miliastra;
        NewsUnavailable = notices.Count == 0;

        Dictionary<int, GameNoticeContent> content = (await details.ConfigureAwait(false))
            .DistinctBy(item => item.Id).ToDictionary(item => item.Id);
        await taskContext.SwitchToMainThreadAsync();
        if (token.IsCancellationRequested || XamlApplicationLifetime.Exiting || IsViewUnloaded.Value)
        {
            return;
        }

        foreach (Announcement item in events.List.Concat(game.List).Concat(miliastra.List))
        {
            if (content.TryGetValue(item.AnnId, out GameNoticeContent? detail))
            {
                item.Content = detail.Html;
            }
        }

        AnnouncementListWrapper Category(int type, string fallback)
        {
            GameNotice[] rows = notices.Where(item => item.Category == type).ToArray();
            return new()
            {
                TypeId = type,
                TypeLabel = rows.FirstOrDefault()?.Label is { Length: > 0 } label ? label : fallback,
                List = [.. rows.Select(item => new Announcement
                {
                    AnnId = item.Id,
                    Type = type,
                    Title = item.Title,
                    Subtitle = item.Subtitle,
                    Banner = item.Banner,
                    StartTime = item.Start,
                    EndTime = item.End,
                    Content = string.Empty,
                })],
            };
        }
    }

    private async Task LoadOptionalContentAsync(bool hasMetadata, CancellationToken token)
    {
        await Task.CompletedTask.ConfigureAwait(ConfigureAwaitOptions.ForceYielding);
        token.ThrowIfCancellationRequested();
        InitializeMiyoliveCodeAsync(token).AsTask().SafeForget();
        if (!LocalSetting.Get(SettingKeys.IsHomeAnnouncementActivityCalendarPresented, true))
        {
            return;
        }

        List<PublicActivity> schedule = await PublicFeedClient.Shared
            .GetScheduleAsync(cultureOptions.LanguageCode, HutaoRuntime.LocalCacheDirectory, token).ConfigureAwait(false);
        if (schedule.Count == 0 || XamlApplicationLifetime.Exiting || IsViewUnloaded.Value)
        {
            return;
        }

        CalendarMetadataContext? metadata = hasMetadata
            ? await metadataService.GetContextAsync<CalendarMetadataContext>(token).ConfigureAwait(false)
            : null;
        bool previews = LocalSetting.Get(SettingKeys.HomeAnnouncementActPreviewEnabled, false);
        long now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        ImmutableArray<HomeActivity> cards = [.. schedule.Where(a => a.IsVisible(now, previews)).Select(a => new HomeActivity(a, metadata, now))];

        token.ThrowIfCancellationRequested();
        await taskContext.SwitchToMainThreadAsync();
        if (token.IsCancellationRequested || XamlApplicationLifetime.Exiting || IsViewUnloaded.Value ||
            !LocalSetting.Get(SettingKeys.IsHomeAnnouncementActivityCalendarPresented, true))
        {
            return;
        }

        Activities = cards;
        // Recalculate locally. Do not poll a provider every minute. The page
        // cancels this token on unload, including when navigating to settings.
        using PeriodicTimer timer = new(TimeSpan.FromMinutes(1));
        while (!Activities.IsDefaultOrEmpty && await timer.WaitForNextTickAsync(token).ConfigureAwait(false))
        {
            await taskContext.SwitchToMainThreadAsync();
            if (XamlApplicationLifetime.Exiting || IsViewUnloaded.Value || token.IsCancellationRequested)
            {
                return;
            }

            now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            ImmutableArray<HomeActivity> active = [.. Activities.Where(card => card.Refresh(now))];
            if (active.Length != Activities.Length)
            {
                Activities = active;
            }
        }
    }

    [SuppressMessage("", "SH003")]
    private async ValueTask InitializeMiyoliveCodeAsync(CancellationToken token)
    {
        using (IServiceScope scope = serviceProvider.CreateScope())
        {
            IUserService userService = scope.ServiceProvider.GetRequiredService<IUserService>();
            if (await userService.GetCurrentUserAndUidAsync().ConfigureAwait(false) is not { IsOversea: false } userAndUid)
            {
                return;
            }

            token.ThrowIfCancellationRequested();
            IHomeClient homeClient = scope.ServiceProvider
                .GetRequiredService<IOverseaSupportFactory<IHomeClient>>()
                .CreateFor(userAndUid);

            try
            {
                Response<NewHomeNewInfo> newHomeInfoResponse = await homeClient.GetNewHomeInfoAsync(2, token).ConfigureAwait(false);

                if (!ResponseValidator.TryValidateWithoutUINotification(newHomeInfoResponse, out NewHomeNewInfo? newHomeInfo))
                {
                    return;
                }

                Uri url;
                if (newHomeInfo.Lives is [{ Data.LiveUrl: { } url1 }, ..])
                {
                    url = url1;
                }
                else if (newHomeInfo.Navigator.SingleOrDefault(nav => nav.Name.EqualsAny(["直播兑换码", "前瞻直播"], StringComparison.OrdinalIgnoreCase)) is { AppPath: { } url2 })
                {
                    url = url2;
                }
                else
                {
                    return;
                }

                if (ActIdExtractor.Match(url.OriginalString) is not { Success: true, Groups: [_, { Value: { } actId }, ..] })
                {
                    return;
                }

                IMiyoliveClient miyoliveClient = scope.ServiceProvider
                    .GetRequiredService<IOverseaSupportFactory<IMiyoliveClient>>()
                    .CreateFor(userAndUid);

                Response<CodeListWrapper> codeListResponse = await miyoliveClient.RefreshCodeAsync(actId, token).ConfigureAwait(false);
                if (!ResponseValidator.TryValidateWithoutUINotification(codeListResponse, out CodeListWrapper? wrapper))
                {
                    return;
                }

                ImmutableArray<CodeWrapper> wrappers = wrapper.CodeList.SelectAsArray(static wrapper => wrapper.WithTitle(wrapper.Title.DecodeHtml()));
                wrappers = [.. wrappers.Where(static wrapper => !string.IsNullOrEmpty(wrapper.Code))];
                if (wrappers.IsEmpty)
                {
                    return;
                }

                token.ThrowIfCancellationRequested();
                await taskContext.SwitchToMainThreadAsync();
                token.ThrowIfCancellationRequested();
                RedeemCodes = wrappers;
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
                throw;
            }
            catch (Exception ex) when (IsNetworkRelatedException(ex))
            {
                // Redeem codes are optional. Leave the flyout hidden while offline.
            }
        }
    }

    private static bool IsNetworkRelatedException(Exception ex)
    {
        return ex switch
        {
            HttpRequestException httpRequestException => HttpRequestExceptionHandling.HttpRequestExceptionToNetworkError(httpRequestException) is not NetworkError.NULL
                || httpRequestException.StatusCode is System.Net.HttpStatusCode.RequestTimeout
                || (httpRequestException.StatusCode.HasValue && (int)httpRequestException.StatusCode.Value >= 500),
            TimeoutException => true,
            IOException => true,
            OperationCanceledException => true,
            _ => false,
        };
    }

    [Command("CopyCodeCommand")]
    private async Task CopyCodeToClipboardAsync(string? code)
    {
        SentrySdk.AddBreadcrumb(BreadcrumbFactory.CreateUI("Copy redeem code to ClipBoard", "AnnouncementPage.Command"));

        if (string.IsNullOrEmpty(code))
        {
            return;
        }

        await serviceProvider.GetRequiredService<IClipboardProvider>().SetTextAsync(code).ConfigureAwait(false);
        serviceProvider.GetRequiredService<IMessenger>().Send(InfoBarMessage.Success(SH.ViewPageAnnouncementRedeemCodeCopySucceed));
    }

    private void InitializeDashboard()
    {
        List<CardReference> result = [];

        if (LocalSetting.Get(SettingKeys.IsHomeCardLaunchGamePresented, true))
        {
            result.Add(CardReference.Create(new LaunchGameCard(serviceProvider), SettingKeys.HomeCardLaunchGameOrder));
        }

        if (LocalSetting.Get(SettingKeys.IsHomeCardGachaStatisticsPresented, true))
        {
            result.Add(CardReference.Create(new GachaStatisticsCard(serviceProvider), SettingKeys.HomeCardGachaStatisticsOrder));
        }

        if (LocalSetting.Get(SettingKeys.IsHomeCardAchievementPresented, true))
        {
            result.Add(CardReference.Create(new AchievementCard(serviceProvider), SettingKeys.HomeCardAchievementOrder));
        }

        if (LocalSetting.Get(SettingKeys.IsHomeCardDailyNotePresented, true))
        {
            result.Add(CardReference.Create(new DailyNoteCard(serviceProvider), SettingKeys.HomeCardDailyNoteOrder));
        }

        if (LocalSetting.Get(SettingKeys.IsHomeCardTravelersDiaryPresented, true))
        {
            result.Add(CardReference.Create(new TravelersDiaryCard(serviceProvider), SettingKeys.HomeCardTravelersDiaryOrder));
        }

        if (LocalSetting.Get(SettingKeys.IsHomeCardCalendarPresented, true))
        {
            result.Add(CardReference.Create(new CalendarCard(serviceProvider), SettingKeys.HomeCardCalendarOrder));
        }

        if (LocalSetting.Get(SettingKeys.IsHomeCardSignInPresented, true))
        {
            result.Add(CardReference.Create(new SignInCard(serviceProvider), SettingKeys.HomeCardSignInOrder));
        }

        Cards = result.SortBy(r => r.Order);
    }
}
