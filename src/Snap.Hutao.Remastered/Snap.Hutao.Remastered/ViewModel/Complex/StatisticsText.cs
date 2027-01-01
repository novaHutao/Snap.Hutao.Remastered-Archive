// Licensed under the MIT license.

using Snap.Hutao.Remastered.Service.Hutao;

namespace Snap.Hutao.Remastered.ViewModel.Complex;

internal static class StatisticsText
{
    internal static string Source(StatisticsProvider provider) => provider switch
    {
        StatisticsProvider.Kirara => SH.ViewStatsKirara,
        StatisticsProvider.Extended => "Hutao Extended",
        StatisticsProvider.Paimon => "Paimon.moe",
        _ => $"{SH.ViewStatsKirara} / Hutao Extended",
    };

    internal static string Report(int season, int? count, string? updated, bool cached, bool last, string source)
    {
        string period = last ? SH.ViewStatsPrevious : SH.ViewStatsCurrent;
        string result = count switch
        {
            null => SH.ViewStatsUnavailable,
            0 => SH.ViewStatsEmpty,
            _ => $"{SH.FormatViewStatsSamples(count.Value)} · {updated}",
        };

        if (count is > 0 and < 30)
        {
            result += $" · {SH.ViewStatsSmall}";
        }

        return $"{source} · {period} #{season} · {result}" + (cached ? $" · {SH.ViewStatsCached}" : string.Empty);
    }

    internal static string Personal(uint season, IEnumerable<IEnumerable<string>> battles)
    {
        // Count a character at most once per battle (Theater round). The selected
        // entry can be historical, so always include its own schedule number.
        var leaders = battles.SelectMany(battle => battle.Distinct())
            .GroupBy(name => name).OrderByDescending(group => group.Count()).ThenBy(group => group.Key)
            .Take(4).Select(group => $"{group.Key} × {group.Count()}");
        string names = string.Join("   ", leaders);
        return names.Length > 0 ? $"{SH.ViewStatsLocal} #{season} · {names}" : string.Empty;
    }
}
