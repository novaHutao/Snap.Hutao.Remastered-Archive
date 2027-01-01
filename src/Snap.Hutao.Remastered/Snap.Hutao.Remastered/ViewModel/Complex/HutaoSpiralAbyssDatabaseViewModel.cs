// Copyright (c) DGP Studio. All rights reserved.
// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.Service.Metadata;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction;
using Snap.Hutao.Remastered.Web.Hutao.SpiralAbyss;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.ViewModel.Complex;

[BindableCustomPropertyProvider]
[Service(ServiceLifetime.Scoped)]
public sealed partial class HutaoSpiralAbyssDatabaseViewModel : Abstraction.ViewModel
{
    private readonly IMetadataService metadataService;
    private readonly ITaskContext taskContext;

    [GeneratedConstructor]
    public partial HutaoSpiralAbyssDatabaseViewModel(IServiceProvider serviceProvider);

    [ObservableProperty]
    public partial ImmutableArray<AvatarRankView> AvatarUsageRanks { get; set; } = [];

    [ObservableProperty]
    public partial AvatarRankView? SelectedAvatarUsageRank { get; set; }

    [ObservableProperty]
    public partial ImmutableArray<AvatarRankView> AvatarAppearanceRanks { get; set; } = [];

    [ObservableProperty]
    public partial AvatarRankView? SelectedAvatarAppearanceRank { get; set; }

    [ObservableProperty]
    public partial ImmutableArray<AvatarConstellationInfoView> AvatarConstellationInfos { get; set; } = [];

    [ObservableProperty]
    public partial ImmutableArray<TeamAppearanceView> TeamAppearances { get; set; } = [];

    [ObservableProperty]
    public partial TeamAppearanceView? SelectedTeamAppearance { get; set; }

    [ObservableProperty]
    public partial Overview? Overview { get; set; }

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

    private bool last;

    internal void ShowPersonal(SpiralAbyss.SpiralAbyssView? view)
    {
        LocalSummary = view?.Entity?.SpiralAbyss is { } record
            ? StatisticsText.Personal(record.ScheduleId, view.Floors.Source.SelectMany(floor => floor.Levels.EmptyIfDefault())
                .SelectMany(level => level.Battles.EmptyIfDefault()).Select(battle => battle.Avatars.EmptyIfDefault().Select(avatar => avatar.Name)))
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

            CancellationToken token = CancellationToken;
            HutaoSpiralAbyssStatisticsMetadataContext context = await metadataService
                .GetContextAsync<HutaoSpiralAbyssStatisticsMetadataContext>(token).ConfigureAwait(false);
            PublicFeedClient client = PublicFeedClient.Shared;
            Task<PublicReport<AbyssSample>> selected = client.GetAbyssAsync(HutaoRuntime.LocalCacheDirectory, last, refresh, token);
            Task<PublicReport<AbyssSample>>? comparison = last ? null : client.GetAbyssAsync(HutaoRuntime.LocalCacheDirectory, true, refresh, token);
            PublicReport<AbyssSample> report = await selected.ConfigureAwait(false);
            PublicReport<AbyssSample>? previous = comparison is null ? null : await comparison.ConfigureAwait(false);
            token.ThrowIfCancellationRequested();

            await taskContext.SwitchToMainThreadAsync();
            if (!IsViewUnloaded.Value)
            {
                Apply(context, report, previous?.Provider == report.Provider ? previous?.Data : null);
            }
        }
        finally
        {
            await taskContext.SwitchToMainThreadAsync();
            Busy = false;
        }
    }

    private void Apply(HutaoSpiralAbyssStatisticsMetadataContext context, PublicReport<AbyssSample> report, AbyssSample? previous)
    {
        AbyssSample? sample = report.Data;
        Overview? summary = sample?.Summary;
        int season = summary?.ScheduleId ?? PublicStatistics.Season(DateTimeOffset.UtcNow) - (last ? 1 : 0);
        Summary = StatisticsText.Report(season, summary?.SpiralAbyssTotal, summary?.RefreshTime, report.Cached, last, StatisticsText.Source(report.Provider));
        Overview = summary is { SpiralAbyssTotal: > 0 } ? summary : null;

        // A missing previous sample must not be interpreted as 0% usage.
        if (previous?.Summary.ScheduleId != season - 1 || previous.Summary.SpiralAbyssTotal == 0)
        {
            previous = null;
        }

        AvatarAppearanceRanks = Ranks(sample?.Appearance, previous?.Appearance);
        SelectedAvatarAppearanceRank = AvatarAppearanceRanks.FirstOrDefault();
        AvatarUsageRanks = Ranks(sample?.Usage, previous?.Usage);
        SelectedAvatarUsageRank = AvatarUsageRanks.FirstOrDefault();
        TeamAppearances = sample is null ? [] : [.. sample.Teams.OrderByDescending(team => team.Floor)
            .Select(team => new TeamAppearanceView(team, context.IdAvatarMap))
            .Where(team => !team.Up.IsEmpty || !team.Down.IsEmpty)];
        SelectedTeamAppearance = TeamAppearances.FirstOrDefault();

        List<AvatarConstellationInfoView> ownership = [];
        if (sample is not null)
        {
            foreach ((uint id, Ownership item) in sample.Owners.OrderByDescending(pair => pair.Value.Rate))
            {
                if (context.IdAvatarMap.TryGetValue(id, out var avatar))
                {
                    Ownership? prior = previous?.Owners.GetValueOrDefault(id);
                    ownership.Add(new(avatar, item.Rate, prior?.Rate)
                    {
                        Rates = [.. item.Constellations.Select((rate, index) => new RateAndDelta(rate, prior?.Constellations[index]))],
                    });
                }
            }
        }

        AvatarConstellationInfos = [.. ownership];
        HasData = Overview is not null;
        if (HasData)
        {
            string floors = string.Join(", ", (sample?.Usage ?? []).Concat(sample?.Appearance ?? [])
                .Where(row => row.Rates.Keys.Any(id => context.IdAvatarMap.ContainsKey(id)))
                .Select(row => row.Floor).Distinct().OrderDescending());
            if (floors.Length > 0)
            {
                Summary += $" · {SH.FormatViewStatsFloors(floors)}";
            }

            Summary += $" · {SH.FormatViewStatsOwnershipRecords(sample!.Summary.RecordTotal)}";
            if (sample.Partial || AvatarUsageRanks.IsEmpty || AvatarAppearanceRanks.IsEmpty || AvatarConstellationInfos.IsEmpty || TeamAppearances.IsEmpty)
            {
                Summary += $" · {SH.ViewStatsPartial}";
            }
        }

        ImmutableArray<AvatarRankView> Ranks(List<FloorRates>? current, List<FloorRates>? prior)
        {
            List<AvatarRankView> rows = [];
            foreach (FloorRates row in (current ?? []).OrderByDescending(r => r.Floor))
            {
                FloorRates? previousRow = prior?.Find(p => p.Floor == row.Floor);
                List<AvatarView> avatars = [];
                foreach ((uint id, double rate) in row.Rates.OrderByDescending(p => p.Value))
                {
                    if (context.IdAvatarMap.TryGetValue(id, out var avatar))
                    {
                        double? deltaBase = previousRow is not null && previousRow.Rates.TryGetValue(id, out double value) ? value : null;
                        avatars.Add(new(avatar, rate, deltaBase));
                    }
                }

                if (avatars.Count > 0)
                {
                    rows.Add(new() { Floor = SH.FormatModelBindingHutaoComplexRankFloor(row.Floor), Avatars = [.. avatars] });
                }
            }

            return [.. rows];
        }
    }
}
