using Updog.Core.Extensions;

namespace Updog.Core.Insights;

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
    /// <summary>Resolves a preset to an inclusive (since, until) window relative to <paramref name="now"/>. A null until
    /// means "now". Callers should pass the same <paramref name="now"/> to the calculators.</summary>
    public static (DateTimeOffset? Since, DateTimeOffset? Until) ResolveWindow(InsightsTimeframePreset preset, DateTimeOffset now)
    {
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
