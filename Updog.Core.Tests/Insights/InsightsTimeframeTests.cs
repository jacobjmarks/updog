using Updog.Core.Insights;

namespace Updog.Core.Tests.Insights;

public sealed class InsightsTimeframeTests
{
    // Mid-month, mid-year, +10:00: fixed so results don't depend on the machine's clock or time zone.
    private static readonly DateTimeOffset Now = new(2024, 8, 15, 13, 45, 0, TimeSpan.FromHours(10));

    private static DateTimeOffset At(int year, int month, int day) => new(year, month, day, 0, 0, 0, TimeSpan.FromHours(10));

    [Theory]
    [InlineData(InsightsTimeframePreset.Last6Months, 2024, 2, 1)]
    [InlineData(InsightsTimeframePreset.Last12Months, 2023, 8, 1)]
    [InlineData(InsightsTimeframePreset.ThisYear, 2024, 1, 1)]
    public void ResolveWindow_OpenEndedPresets_StartRelativeToNowAndHaveNoEnd(
        InsightsTimeframePreset preset, int year, int month, int day)
    {
        var (since, until) = InsightsTimeframe.ResolveWindow(preset, Now);

        Assert.Equal(At(year, month, day), since);
        Assert.Null(until);
    }

    [Fact]
    public void ResolveWindow_LastYear_SpansTheWholePreviousCalendarYear()
    {
        var (since, until) = InsightsTimeframe.ResolveWindow(InsightsTimeframePreset.LastYear, Now);

        Assert.Equal(At(2023, 1, 1), since);
        Assert.Equal(new DateTimeOffset(2023, 12, 31, 23, 59, 59, 999, TimeSpan.FromHours(10)), until);
    }

    [Fact]
    public void ResolveWindow_UsesTheGivenNowAcrossAMonthBoundary()
    {
        var justBeforeMidnight = new DateTimeOffset(2024, 8, 31, 23, 59, 59, TimeSpan.FromHours(10));

        var (before, _) = InsightsTimeframe.ResolveWindow(InsightsTimeframePreset.Last6Months, justBeforeMidnight);
        var (after, _) = InsightsTimeframe.ResolveWindow(InsightsTimeframePreset.Last6Months, justBeforeMidnight.AddSeconds(1));

        Assert.Equal(At(2024, 2, 1), before);
        Assert.Equal(At(2024, 3, 1), after);
    }
}
