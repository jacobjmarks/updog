using MudBlazor.Extensions;
using Updog.Core.Extensions;

namespace Updog.WebApp.Pages;

public enum InsightsTimeframePreset
{
    Last6Months,
    Last12Months,
    ThisYear,
    LastYear,
}

/// <summary>Shared timeframe preset resolution for the Insights pages.</summary>
public static class InsightsTimeframe
{
    /// <summary>Resolves a preset to an inclusive (since, until) window. A null until means "now".</summary>
    public static (DateTimeOffset? Since, DateTimeOffset? Until) ResolveWindow(InsightsTimeframePreset preset)
    {
        var now = DateTimeOffset.Now;
        switch (preset)
        {
            case InsightsTimeframePreset.Last6Months:
                return (now.AddMonths(-6).StartOfMonth(), null);
            case InsightsTimeframePreset.Last12Months:
                return (now.AddMonths(-12).StartOfMonth(), null);
            case InsightsTimeframePreset.ThisYear:
                return (now.StartOfYear(), null);
            case InsightsTimeframePreset.LastYear:
                var startOfLastYear = now.AddYears(-1).StartOfYear();
                var endOfLastYear = startOfLastYear.EndOfYear();
                return (startOfLastYear, endOfLastYear);
            default:
                throw new ArgumentOutOfRangeException(nameof(preset), preset, null);
        }
    }

    public static string Label(InsightsTimeframePreset preset) => preset switch
    {
        InsightsTimeframePreset.Last6Months => "Last 6 months",
        InsightsTimeframePreset.Last12Months => "Last 12 months",
        InsightsTimeframePreset.ThisYear => "This year",
        InsightsTimeframePreset.LastYear => "Last year",
        _ => preset.ToString(),
    };
}
