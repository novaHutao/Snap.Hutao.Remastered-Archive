// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Core.ExceptionService;
using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.Service.GachaLog.Factory;
using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.Service.Metadata;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction;
using Snap.Hutao.Remastered.ViewModel.Complex;
using Snap.Hutao.Remastered.Web.Hutao.GachaLog;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.ViewModel.GachaLog;

[BindableCustomPropertyProvider]
[Service(ServiceLifetime.Scoped)]
public sealed partial class HutaoCloudStatisticsViewModel : Abstraction.ViewModelSlim
{
    private readonly IMetadataService metadataService;
    private readonly ITaskContext taskContext;

    [GeneratedConstructor(CallBaseConstructor = true)]
    public partial HutaoCloudStatisticsViewModel(IServiceProvider serviceProvider);

    [ObservableProperty]
    public partial HutaoStatistics? Statistics { get; set; }

    [ObservableProperty]
    public partial string Summary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial ImmutableArray<WishTallyView> Tallies { get; set; } = [];

    [ObservableProperty]
    public partial string TallySummary { get; set; } = "Paimon.moe";

    [ObservableProperty]
    public partial bool Last { get; set; }

    [ObservableProperty]
    public partial string SwitchLabel { get; set; } = SH.ViewStatsPrevious;

    [ObservableProperty]
    public partial bool Busy { get; set; }

    protected override Task LoadAsync() => UpdateAsync(false);

    [Command("RefreshStatisticsCommand")]
    private Task RefreshStatisticsAsync() => UpdateAsync(true);

    [Command("SwitchPeriodCommand")]
    private Task SwitchPeriodAsync()
    {
        if (Busy)
        {
            return Task.CompletedTask;
        }

        Last = !Last;
        SwitchLabel = Last ? SH.ViewStatsCurrent : SH.ViewStatsPrevious;
        return UpdateAsync(false);
    }

    private async Task UpdateAsync(bool refresh)
    {
        await taskContext.SwitchToMainThreadAsync();
        if (Busy)
        {
            return;
        }

        Busy = true;
        Tallies = [];
        TallySummary = $"Paimon.moe · {(Last ? SH.ViewStatsPrevious : SH.ViewStatsCurrent)}";
        Summary = string.Empty;
        Statistics = null;
        try
        {
            bool last = Last;
            await taskContext.SwitchToBackgroundAsync();
            CancellationToken token = XamlApplicationLifetime.ShutdownToken;
            await Task.WhenAll(LoadTalliesAsync(last, refresh, token), last ? Task.CompletedTask : LoadDetailsAsync(token)).ConfigureAwait(false);
            await taskContext.SwitchToMainThreadAsync();
            IsInitialized = true;
        }
        catch (ObjectDisposedException)
        {
            // Parent view closed.
        }
        catch (OperationCanceledException) when (XamlApplicationLifetime.ShutdownToken.IsCancellationRequested)
        {
        }
        finally
        {
            await taskContext.SwitchToMainThreadAsync();
            Busy = false;
        }
    }

    private async Task LoadTalliesAsync(bool last, bool refresh, CancellationToken token)
    {
        PublicReport<WishTallies> report = await PublicFeedClient.Shared
            .GetWishTalliesAsync(HutaoRuntime.LocalCacheDirectory, last, refresh, token).ConfigureAwait(false);
        string status = report.Data switch
        {
            null => SH.ViewStatsUnavailable,
            { Rows.Count: 0 } => SH.ViewStatsEmpty,
            { Partial: true } => SH.ViewStatsPartial,
            _ => string.Empty,
        };

        await taskContext.SwitchToMainThreadAsync();
        Tallies = report.Data is null ? [] : [.. report.Data.Rows.Select(row => new WishTallyView(row))];
        if (status.Length != 0)
        {
            TallySummary += $" · {status}";
        }

        if (report.Cached)
        {
            TallySummary += $" · {SH.ViewStatsCached}";
        }
    }

    // The two sources have different participants. The item feed only covers
    // the current event and never supplies a denominator for the Tally table.
    private async Task LoadDetailsAsync(CancellationToken token)
    {
        PublicReport<GachaEventStatistics> report = await PublicFeedClient.Shared.GetWishStatisticsAsync(token).ConfigureAwait(false);
        HutaoStatistics? statistics = null;
        string summary = SH.ViewStatsUnavailable;
        if (report.Data is { } sample)
        {
            long total = PublicStatistics.PullCount(sample);
            summary = total == 0 ? SH.ViewStatsEmpty : SH.FormatViewStatsPulls(total);
            if (total > 0)
            {
                try
                {
                    if (await metadataService.InitializeAsync().ConfigureAwait(false))
                    {
                        HutaoStatisticsFactoryMetadataContext context = await metadataService
                            .GetContextAsync<HutaoStatisticsFactoryMetadataContext>(token).ConfigureAwait(false);
                        statistics = new HutaoStatisticsFactory(context).Create(sample);
                    }
                }
                catch (Exception ex) when (ex is InvalidOperationException or KeyNotFoundException or ArgumentException or HutaoException)
                {
                    // Missing local banner metadata must not hide the validated totals.
                }

                if (statistics is null)
                {
                    summary += $" · {SH.ViewStatsPartial}";
                }
            }
        }

        await taskContext.SwitchToMainThreadAsync();
        Statistics = statistics;
        Summary = $"{StatisticsText.Source(report.Provider)} · {SH.ViewStatsCurrent} · {summary}";
    }
}

[WinRT.GeneratedBindableCustomProperty]
public sealed partial class WishTallyView
{
    internal WishTallyView(WishTally tally)
    {
        Pool = (tally.Banner.Id / 100000) switch
        {
            3 => SH.WebGachaConfigTypeAvatarEventWish,
            4 => SH.WebGachaConfigTypeWeaponEventWish,
            _ => SH.WebGachaConfigTypeChronicledWish,
        };
        Dates = $"{tally.Banner.Start:MM.dd} – {tally.Banner.End:MM.dd}";
        Users = $"{tally.Users:N0}";
        Pulls = $"{tally.Pulls:N0}";
        Legendary = $"{tally.Legendary:N0}";
        Average = $"{tally.Average:N2}";
        Median = $"{tally.Median:0.##}";
        Updated = $"{tally.Updated.ToLocalTime():MM.dd HH:mm}";
    }

    public string Pool { get; }

    public string Dates { get; }

    public string Users { get; }

    public string Pulls { get; }

    public string Legendary { get; }

    public string Average { get; }

    public string Median { get; }

    public string Updated { get; }
}
