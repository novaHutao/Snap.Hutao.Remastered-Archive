// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using Microsoft.UI.Xaml.Controls;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.DependencyInjection.Abstraction;
using Snap.Hutao.Remastered.Factory.ContentDialog;
using Snap.Hutao.Remastered.Service;
using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.Service.Notification;
using Snap.Hutao.Remastered.Service.SignIn;
using Snap.Hutao.Remastered.Service.User;
using Snap.Hutao.Remastered.UI.Xaml.Data;
using Snap.Hutao.Remastered.ViewModel.User;
using Snap.Hutao.Remastered.Web.Hoyolab.Takumi.Event.BbsSignReward;
using Snap.Hutao.Remastered.Web.Response;
using System.Collections.Immutable;
using System.Net.Http;

namespace Snap.Hutao.Remastered.ViewModel.Sign;

[BindableCustomPropertyProvider]
[Service(ServiceLifetime.Transient)]
public sealed partial class SignInViewModel : Abstraction.ViewModelSlim, IRecipient<UserAndUidChangedMessage>
{
    private readonly WeakReference<ScrollViewer> weakScrollViewer = new(default!);

    private readonly IContentDialogFactory contentDialogFactory;
    private readonly CultureOptions cultureOptions;
    private readonly ISignInService signInService;
    private readonly ITaskContext taskContext;
    private readonly IUserService userService;
    private readonly IMessenger messenger;

    private readonly AppOptions appOptions;
    private int generation;
    private int totalSignDay;
    private SignInRewardReSignInfo? resignInfo;

    [GeneratedConstructor(CallBaseConstructor = true)]
    public partial SignInViewModel(IServiceProvider serviceProvider);

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasRewards))]
    public partial IAdvancedCollectionView<AwardView>? Awards { get; set; }

    [ObservableProperty]
    public partial string? TotalSignInDaysHint { get; set; }

    [ObservableProperty]
    public partial string? CurrentUid { get; set; }

    [ObservableProperty]
    public partial bool IsTodaySigned { get; set; }

    public bool HasRewards => Awards is not null;

    [ObservableProperty]
    public partial bool HasPersonalRewards { get; set; }

    [ObservableProperty]
    public partial bool CanResign { get; set; }

    [ObservableProperty]
    public partial bool RetryVisible { get; set; }

    [ObservableProperty]
    public partial string StatusHint { get; set; } = SH.ViewCardSignInGuest;

    public void Receive(UserAndUidChangedMessage message)
    {
        // An account change always supersedes the previous request, including logout
        // while an authenticated response or public preview is still in flight.
        RefreshAsync(Interlocked.Increment(ref generation), message.UserAndUid).SafeForget();
    }

    public void AttachXamlElement(ScrollViewer scrollViewer)
    {
        weakScrollViewer.SetTarget(scrollViewer);
    }

    protected override async Task LoadAsync()
    {
        int request = Interlocked.Increment(ref generation);
        UserAndUid? selected = await userService.GetCurrentUserAndUidAsync().ConfigureAwait(false);
        await RefreshAsync(request, selected).ConfigureAwait(false);
    }

    private bool IsCurrent(int request) => request == Volatile.Read(ref generation) &&
        !IsViewUnloaded.Value && !XamlApplicationLifetime.Exiting;

    private async Task RefreshAsync(int request, UserAndUid? userAndUid, bool postSign = false, bool postResign = false)
    {
        try
        {
            await taskContext.SwitchToMainThreadAsync();
            if (!IsCurrent(request))
            {
                return;
            }

            // Clear the previous identity and claimed flags before contacting any service.
            HasPersonalRewards = false;
            CanResign = false;
            Awards = default;
            CurrentUid = default;
            TotalSignInDaysHint = default;
            IsTodaySigned = false;
            RetryVisible = false;
            totalSignDay = 0;
            resignInfo = default;
            StatusHint = userAndUid is null ? SH.ViewCardSignInGuest : SH.ViewCardSignInUnavailable;
            IsInitialized = userAndUid is null;

            await taskContext.SwitchToBackgroundAsync();
            if (userAndUid is null)
            {
                List<DailyReward> preview = await PublicFeedClient.Shared.GetRewardPreviewAsync(
                    cultureOptions.LanguageCode, appOptions.Region.Value.IsOversea(), HutaoRuntime.LocalCacheDirectory, default).ConfigureAwait(false);
                if (preview.Count > 0 && IsCurrent(request))
                {
                    ImmutableArray<AwardView> views = [.. preview.Select((reward, index) => new AwardView
                    {
                        Index = index + 1,
                        Name = reward.Name,
                        Icon = reward.Icon,
                        Count = reward.Count,
                    })];
                    IAdvancedCollectionView<AwardView> awards = views.AsAdvancedCollectionView();
                    await taskContext.SwitchToMainThreadAsync();
                    if (IsCurrent(request))
                    {
                        TotalSignInDaysHint = SH.ViewCardSignInPreview;
                        Awards = awards;
                        ScrollToNextAward();
                    }
                }

                return;
            }

            await LoadPersonalRewardsAsync(request, userAndUid, postSign, postResign).ConfigureAwait(false);
        }
        catch (Exception error) when (error is ObjectDisposedException or HttpRequestException or OperationCanceledException or TimeoutException or System.IO.IOException or System.Text.Json.JsonException)
        {
            // The card exposes a retry action without opening a notification on Home.
        }
        finally
        {
            if (IsCurrent(request))
            {
                await taskContext.SwitchToMainThreadAsync();
                if (IsCurrent(request))
                {
                    RetryVisible = !HasRewards;
                    IsInitialized = true;
                }
            }
        }
    }

    [SuppressMessage("", "SH003")]
    private async Task LoadPersonalRewardsAsync(int request, UserAndUid userAndUid, bool postSign, bool postResign)
    {
        using CancellationTokenSource timeout = new(TimeSpan.FromSeconds(15));
        using IServiceScope scope = ServiceProvider.CreateScope();
        ISignInClient client = scope.ServiceProvider.GetRequiredService<IOverseaSupportFactory<ISignInClient>>()
            .Create(userAndUid.IsOversea);
        Response<Reward> rewardResponse = await client.GetRewardAsync(userAndUid.User, timeout.Token).ConfigureAwait(false);
        if (!IsCurrent(request) || !ResponseValidator.TryValidateWithoutUINotification(rewardResponse, out Reward? reward) ||
            reward.Month is < 1 or > 12 || reward.Awards.IsDefaultOrEmpty)
        {
            return;
        }

        Response<SignInRewardInfo> infoResponse = await client.GetInfoAsync(userAndUid, timeout.Token).ConfigureAwait(false);
        if (!IsCurrent(request) || !ResponseValidator.TryValidateWithoutUINotification(infoResponse, out SignInRewardInfo? info) ||
            info.TotalSignDay < 0 || info.TotalSignDay > reward.Awards.Length)
        {
            return;
        }

        ImmutableArray<AwardView> views = reward.Awards.SelectAsArray(AwardView.Create);
        foreach (AwardView award in views.Take(info.TotalSignDay))
        {
            award.IsClaimed = true;
        }

        IAdvancedCollectionView<AwardView> advancedViews = views.AsAdvancedCollectionView();
        await taskContext.SwitchToMainThreadAsync();
        if (!IsCurrent(request))
        {
            return;
        }

        totalSignDay = info.TotalSignDay;
        IsTodaySigned = info.IsSign;
        CurrentUid = userAndUid.Uid.ToString();
        string monthName = cultureOptions.CurrentCulture.Value.DateTimeFormat.MonthNames[reward.Month - 1];
        TotalSignInDaysHint = SH.FormatViewModelSignInTotalSignInDaysHint(monthName, info.TotalSignDay);
        Awards = advancedViews;
        HasPersonalRewards = true;
        IsInitialized = true;
        ScrollToCurrentOrNextAward(postSign || postResign);
        if ((postSign || postResign) && info.TotalSignDay > 0)
        {
            Award award = reward.Awards[info.TotalSignDay - 1];
            messenger.Send(InfoBarMessage.Success(postSign
                ? SH.FormatServiceSignInSuccessReward(award.Name, award.Count)
                : SH.FormatServiceReSignInSuccessReward(award.Name, award.Count)));
        }

        // A failure to obtain make-up costs must not blank a successful check-in.
        await taskContext.SwitchToBackgroundAsync();
        Response<SignInRewardReSignInfo> extra = await client.GetResignInfoAsync(userAndUid, timeout.Token).ConfigureAwait(false);
        if (ResponseValidator.TryValidateWithoutUINotification(extra, out SignInRewardReSignInfo? value))
        {
            await taskContext.SwitchToMainThreadAsync();
            if (IsCurrent(request))
            {
                resignInfo = value;
                CanResign = true;
            }
        }
    }

    [Command("ScrollToNextAwardCommand")]
    private void ScrollToNextAward()
    {
        ScrollToCurrentOrNextAward();
    }

    private void ScrollToCurrentOrNextAward(bool current = false)
    {
        if (!weakScrollViewer.TryGetTarget(out ScrollViewer? scrollViewer))
        {
            return;
        }

        DateTime now = DateTime.Now;
        int daysInMonth = DateTime.DaysInMonth(now.Year, now.Month);
        int rows = (int)Math.Ceiling(daysInMonth / 7.0);

        int rowIndex = (Math.Clamp(current ? totalSignDay : totalSignDay + 1, 1, daysInMonth) - 1) / 7;
        double offset = rowIndex * (scrollViewer.ExtentHeight / rows);
        scrollViewer.ChangeView(null, offset, null);
    }

    [Command("ClaimSignInRewardCommand")]
    private async Task ClaimSignInRewardAsync()
    {
        int request = Volatile.Read(ref generation);
        if (!HasPersonalRewards || await userService.GetCurrentUserAndUidAsync().ConfigureAwait(false) is not { } userAndUid ||
            !IsCurrent(request) || userAndUid.Uid.ToString() != CurrentUid)
        {
            messenger.Send(InfoBarMessage.Warning(SH.MustSelectUserAndUid));
            return;
        }

        if (await signInService.ClaimSignInRewardAsync(userAndUid).ConfigureAwait(false))
        {
            await RefreshAsync(request, userAndUid, postSign: true).ConfigureAwait(false);
        }
    }

    [Command("ClaimResignInRewardCommand")]
    private async Task ClaimResignInRewardAsync()
    {
        int request = Volatile.Read(ref generation);
        if (!HasPersonalRewards || await userService.GetCurrentUserAndUidAsync().ConfigureAwait(false) is not { } userAndUid ||
            !IsCurrent(request) || userAndUid.Uid.ToString() != CurrentUid)
        {
            messenger.Send(InfoBarMessage.Warning(SH.MustSelectUserAndUid));
            return;
        }

        string content = userAndUid.IsOversea
            ? SH.FormatViewModelSignInReSignInDialogContentOversea(resignInfo?.Cost, resignInfo?.QualityCount)
            : SH.FormatViewModelSignInReSignInDialogContent(resignInfo?.CoinCost, resignInfo?.CoinCount);

        ContentDialogResult result = await contentDialogFactory.CreateForConfirmCancelAsync(SH.ViewModelSignInReSignInDialogTitle, content).ConfigureAwait(false);
        if (result is not ContentDialogResult.Primary || !CanResign || !IsCurrent(request))
        {
            return;
        }

        if (await signInService.ClaimResignInRewardAsync(userAndUid).ConfigureAwait(false))
        {
            await RefreshAsync(request, userAndUid, postResign: true).ConfigureAwait(false);
        }
    }
}