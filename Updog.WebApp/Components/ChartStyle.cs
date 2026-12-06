using MudBlazor;

namespace Updog.WebApp.Components;

/// <summary>Chart defaults shared by every time-series chart, so lines use the app accent rather than MudBlazor's
/// default series blue and axes stay readable.</summary>
public static class ChartStyle
{
    // The dark-theme primary: legible on both the dark and light page backgrounds, which the chart palette cannot follow.
    public const string Accent = "#776be7";

    public static TimeSeriesChartOptions TimeSeries() => new()
    {
        ChartPalette = [Accent],
        YAxisFormat = "C0",
        YAxisTicks = 8,
        LineStrokeWidth = 2,
        ShowLegend = false,
    };
}
