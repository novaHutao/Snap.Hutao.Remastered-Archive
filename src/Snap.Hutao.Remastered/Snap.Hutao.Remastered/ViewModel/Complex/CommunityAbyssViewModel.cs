// Licensed under the MIT license.

using CommunityToolkit.Mvvm.ComponentModel;
using Snap.Hutao.Remastered.Core;
using Snap.Hutao.Remastered.Model.Metadata.Avatar;
using Snap.Hutao.Remastered.Model.Metadata.Converter;
using Snap.Hutao.Remastered.Service;
using Snap.Hutao.Remastered.Service.Calendar;
using Snap.Hutao.Remastered.Service.Hutao;
using Snap.Hutao.Remastered.Service.Metadata;
using Snap.Hutao.Remastered.Service.Metadata.ContextAbstraction;
using System.Collections.Immutable;

namespace Snap.Hutao.Remastered.ViewModel.Complex;

[BindableCustomPropertyProvider]
[Service(ServiceLifetime.Scoped)]
public sealed partial class CommunityAbyssViewModel : Abstraction.ViewModel
{
    private readonly IMetadataService metadataService;
    private readonly ITaskContext taskContext;
    private readonly CultureOptions cultureOptions;
    private List<CommunityCharacterView> allCharacters = [];
    private List<CommunityTeamView> allTeams = [];
    private bool last;
    private string order = "usage";

    [GeneratedConstructor]
    public partial CommunityAbyssViewModel(IServiceProvider serviceProvider);

    [ObservableProperty]
    public partial bool Busy { get; set; }

    [ObservableProperty]
    public partial bool HasData { get; set; }

    [ObservableProperty]
    public partial string Summary { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string SwitchLabel { get; set; } = SH.ViewStatsPrevious;

    [ObservableProperty]
    public partial string Filter { get; set; } = string.Empty;

    [ObservableProperty]
    public partial string UsageLabel { get; set; } = SH.ViewStatsUsage + " ↓";

    [ObservableProperty]
    public partial string AppearanceLabel { get; set; } = SH.ViewStatsAppearance;

    [ObservableProperty]
    public partial string OwnershipLabel { get; set; } = SH.ViewStatsOwnership;

    [ObservableProperty]
    public partial ImmutableArray<CommunityCharacterView> Characters { get; set; } = [];

    [ObservableProperty]
    public partial ImmutableArray<CommunityTeamView> Teams { get; set; } = [];

    partial void OnFilterChanged(string value) => ApplyFilter();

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

    [Command("OrderReportCommand")]
    private void OrderReport(string column)
    {
        order = column;
        UsageLabel = SH.ViewStatsUsage + (order == "usage" ? " ↓" : string.Empty);
        AppearanceLabel = SH.ViewStatsAppearance + (order == "appearance" ? " ↓" : string.Empty);
        OwnershipLabel = SH.ViewStatsOwnership + (order == "ownership" ? " ↓" : string.Empty);
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        string search = Filter?.Trim() ?? string.Empty;
        Characters = [.. allCharacters.Where(item => item.Matches(search))
            .OrderByDescending(item => order switch
            {
                "appearance" => item.Source.Used,
                "ownership" => item.Source.Owned,
                _ => (double)item.Source.Used / item.Source.Owned,
            })
            .ThenByDescending(item => item.Source.Used)];
        Teams = [.. allTeams.Where(team => team.Matches(search))];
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
            string locale = cultureOptions.LanguageCode;
            CancellationToken token = CancellationToken;
            await taskContext.SwitchToBackgroundAsync();
            PublicFeedClient client = PublicFeedClient.Shared;
            PublicReport<CommunitySample> report = await client.GetCommunityAsync(HutaoRuntime.LocalCacheDirectory, last, refresh, token).ConfigureAwait(false);
            CommunitySample? data = report.Data;
            List<CommunityCharacterView> characters = [];
            List<CommunityTeamView> teams = [];
            if (data is { Count: > 0 })
            {
                Dictionary<string, Avatar> avatars = new(StringComparer.OrdinalIgnoreCase);
                if (await metadataService.InitializeAsync().ConfigureAwait(false))
                {
                    HutaoSpiralAbyssStatisticsMetadataContext context = await metadataService
                        .GetContextAsync<HutaoSpiralAbyssStatisticsMetadataContext>(token).ConfigureAwait(false);
                    foreach (Avatar avatar in context.IdAvatarMap.Values)
                    {
                        avatars.TryAdd(avatar.Name, avatar);
                    }

                    if (locale != "zh-cn" && !locale.StartsWith("en", StringComparison.OrdinalIgnoreCase))
                    {
                        foreach ((uint id, string name) in await client.GetWikiNamesAsync(
                            WikiItemKind.Character, HutaoRuntime.LocalCacheDirectory, token).ConfigureAwait(false))
                        {
                            if (context.IdAvatarMap.TryGetValue(id, out var avatar))
                            {
                                avatars.TryAdd(name, avatar);
                            }
                        }
                    }
                }

                // Resolve only exact names. An unknown hero still gets a text
                // row even if the installed metadata predates their release.
                Dictionary<string, CommunityCharacterView> charactersByName = new(StringComparer.Ordinal);
                foreach (CommunityCharacter row in data.Characters)
                {
                    Avatar? avatar = avatars.GetValueOrDefault(row.Chinese) ?? avatars.GetValueOrDefault(row.English);
                    CommunityCharacterView item = new(row, avatar, data.Count, locale.StartsWith("zh", StringComparison.OrdinalIgnoreCase));
                    characters.Add(item);
                    charactersByName.Add(row.Chinese, item);
                }

                teams = [.. data.Teams.OrderByDescending(team => team.First + team.Second)
                    .Select(team => new CommunityTeamView(team, charactersByName, data.Count))];
            }

            token.ThrowIfCancellationRequested();
            await taskContext.SwitchToMainThreadAsync();
            if (!IsViewUnloaded.Value)
            {
                int period = data?.Season ?? PublicStatistics.Season(DateTimeOffset.UtcNow) - (last ? 1 : 0);
                Summary = StatisticsText.Report(period, data?.Count, data?.Updated.ToLocalTime().ToString("MM.dd HH:mm"),
                    report.Cached, last, SH.ViewStatsCommunity);
                if (data is { Count: > 0 } && teams.Count == 0)
                {
                    Summary += $" · {SH.ViewStatsPartial}";
                }

                allCharacters = characters;
                allTeams = teams;
                ApplyFilter();
                HasData = characters.Count > 0;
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
public sealed partial class CommunityCharacterView
{
    internal CommunityCharacterView(CommunityCharacter row, Avatar? avatar, int count, bool chinese)
    {
        Source = row;
        Name = avatar?.Name ?? (chinese || row.English.Length == 0 ? row.Chinese : row.English);
        Icon = avatar is null ? null : AvatarIconConverter.IconNameToUri(avatar.Icon);
        Usage = $"{(double)row.Used / row.Owned:P1}";
        Appearance = $"{(double)row.Used / count:P1}";
        Ownership = $"{(double)row.Owned / count:P1}";
        Details = $"{Name}   {row.Used:N0} / {row.Owned:N0} / {count:N0}";
        if (row.Constellations.Length == 7)
        {
            Constellations = $"{row.Constellations[0]:P1} / {row.Constellations[6]:P1}";
            Details += "\n" + string.Join("   ", row.Constellations.Select((rate, level) => $"C{level} {rate:P1}"));
        }
    }

    internal CommunityCharacter Source { get; }

    public string Name { get; }

    public Uri? Icon { get; }

    public string Usage { get; }

    public string Appearance { get; }

    public string Ownership { get; }

    public string Constellations { get; } = "—";

    public string Details { get; }

    internal bool Matches(string filter) => Name.Contains(filter, StringComparison.OrdinalIgnoreCase) ||
        Source.Chinese.Contains(filter, StringComparison.OrdinalIgnoreCase) || Source.English.Contains(filter, StringComparison.OrdinalIgnoreCase);
}

[WinRT.GeneratedBindableCustomProperty]
public sealed partial class CommunityTeamView
{
    private readonly CommunityCharacterView[] members;

    internal CommunityTeamView(CommunityTeam team, Dictionary<string, CommunityCharacterView> characters, int count)
    {
        members = [.. team.Members.Select(name => characters[name])];
        Names = string.Join(" · ", members.Select(member => member.Name));
        First = team.First.ToString("N0");
        Second = team.Second.ToString("N0");
        Appearance = $"{(double)(team.First + team.Second) / count:P1}";
    }

    public string Names { get; }

    public string First { get; }

    public string Second { get; }

    public string Appearance { get; }

    internal bool Matches(string filter) => members.Any(member => member.Matches(filter));
}
