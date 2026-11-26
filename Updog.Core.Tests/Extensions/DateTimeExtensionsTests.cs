using Updog.Core.Extensions;

namespace Updog.Core.Tests.Extensions;

public sealed class DateTimeExtensionsTests
{
    private static readonly DateTimeOffset MidMonthAustralia = new(2024, 2, 15, 10, 30, 45, TimeSpan.FromHours(10));

    [Fact]
    public void StartOfMonth_ReturnsFirstDayAtMidnight_KeepingOffset()
    {
        var result = MidMonthAustralia.StartOfMonth();

        Assert.Equal(new DateTimeOffset(2024, 2, 1, 0, 0, 0, TimeSpan.FromHours(10)), result);
        Assert.Equal(TimeSpan.FromHours(10), result.Offset);
    }

    [Fact]
    public void StartOfYear_ReturnsFirstJanuaryAtMidnight_KeepingOffset()
    {
        var result = MidMonthAustralia.StartOfYear();

        Assert.Equal(new DateTimeOffset(2024, 1, 1, 0, 0, 0, TimeSpan.FromHours(10)), result);
        Assert.Equal(TimeSpan.FromHours(10), result.Offset);
    }

    [Fact]
    public void EndOfYear_ReturnsLastMillisecondOfDecember_KeepingOffset()
    {
        var result = MidMonthAustralia.EndOfYear();

        Assert.Equal(new DateTimeOffset(2024, 12, 31, 23, 59, 59, 999, TimeSpan.FromHours(10)), result);
        Assert.Equal(TimeSpan.FromHours(10), result.Offset);
    }

    [Fact]
    public void StartOfMonth_UsesLocalDateNotUtc()
    {
        // 00:30 on 1 March in +10 is still 14:30 on 28 Feb UTC; the month must be March.
        var justAfterMidnight = new DateTimeOffset(2024, 3, 1, 0, 30, 0, TimeSpan.FromHours(10));

        Assert.Equal(new DateTimeOffset(2024, 3, 1, 0, 0, 0, TimeSpan.FromHours(10)), justAfterMidnight.StartOfMonth());
    }
}
