// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Model.Metadata.Avatar;
using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.Service.Metadata;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.ViewModel.Complex;

[BindableCustomPropertyProvider]
[Service(ServiceLifetime.Scoped)]
public sealed partial class HutaoRoleCombatDatabaseViewModel : Abstraction.ViewModel
{
    private readonly IMetadataService metadataService;
    private readonly ITaskContext taskContext;
    private bool last;

    [GeneratedConstructor]
    public partial HutaoRoleCombatDatabaseViewModel(IServiceProvider serviceProvider);

    [ObservableProperty]
    public partial int RecordTotal { get; set; }

    [ObservableProperty]
    public partial ImmutableArray<TheaterCharacterView> AvatarAppearances { get; set; } = [];

    [ObservableProperty]
    public partial bool HasData { get; set; }

    [ObservableProperty]
    public partial bool Busy { get; set; }

    [ObservableProperty]
    public partial string Summary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string LocalSummary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SwitchLabel { get; set; } = SH.ViewStatsPrevious;

    internal void ShowPersonal(RoleCombat.RoleCombatView? view)
    {
        LocalSummary = view?.Entity is { } entry
            ? StatisticsText.Personal(entry.ScheduleId, view.Rounds.EmptyIfDefault().Select(round => round.Avatars.EmptyIfDefault().Select(avatar => avatar.Name)))
            : string.Empty;
    }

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

        last = !last;
        SwitchLabel = last ? SH.ViewStatsCurrent : SH.ViewStatsPrevious;
        return UpdateAsync(false);
    }

    private async Task UpdateAsync(bool refresh)
    {
        await taskContext.SwitchToMainThreadAsync();
        if (Busy || IsViewUnloaded.Value)
        {
            return;
        }

        Busy = true;
        try
        {
            await taskContext.SwitchToBackgroundAsync();
            if (!await metadataService.InitializeAsync().ConfigureAwait(false))
            {
                await taskContext.SwitchToMainThreadAsync();
                Summary = SH.ViewStatsUnavailable;
                return;
            }

            HutaoRoleCombatStatisticsMetadataContext context = await metadataService
                .GetContextAsync<HutaoRoleCombatStatisticsMetadataContext>(CancellationToken).ConfigureAwait(false);
            PublicReport<TheaterSample> report = await PublicFeedClient.Shared
                .GetTheaterAsync(HutaoRuntime.LocalCacheDirectory, last, refresh, CancellationToken).ConfigureAwait(false);
            CancellationToken.ThrowIfCancellationRequested();
            await taskContext.SwitchToMainThreadAsync();
            if (IsViewUnloaded.Value)
            {
                return;
            }

            TheaterSample? sample = report.Data;
            int season = sample?.Schedule ?? PublicStatistics.Season(DateTimeOffset.UtcNow, true) - (last ? 1 : 0);
            string? updated = sample is { Timestamp: > 0 } ? $"{DateTimeOffset.FromUnixTimeMilliseconds(sample.Timestamp).ToLocalTime():MM.dd HH:mm}" : null;
            RecordTotal = sample?.Records ?? 0;
            AvatarAppearances = sample is null ? [] : [.. sample.Rates.OrderByDescending(pair => pair.Value)
                .Where(pair => context.IdAvatarMap.ContainsKey(pair.Key))
                .Select(pair => new TheaterCharacterView(context.IdAvatarMap[pair.Key], pair.Value, sample.Records))];
            Summary = StatisticsText.Report(season, sample?.Records, updated, report.Cached, last, StatisticsText.Source(report.Provider));
            HasData = !AvatarAppearances.IsEmpty;
            if (RecordTotal > 0 && AvatarAppearances.IsEmpty)
            {
                Summary += $" · {SH.ViewStatsPartial}";
            }
        }
        finally
        {
            await taskContext.SwitchToMainThreadAsync();
            Busy = false;
        }
    }
}

[WinRT.GeneratedBindableCustomProperty]
public sealed partial class TheaterCharacterView : AvatarView
{
    internal TheaterCharacterView(Avatar avatar, double rate, int total)
        : base(avatar, rate)
    {
        // Rounded source rates are insufficient to recover an exact count.
        double numerator = rate * total;
        Count = Math.Abs(numerator - Math.Round(numerator)) < 0.0000001 ? $"{numerator:0} / {total}" : string.Empty;
    }

    public string Count { get; }
}
