namespace Updog.Core.Extensions;

public static class DateTimeExtensions
{
    public static DateTimeOffset StartOfMonth(this DateTimeOffset self) =>
        new(self.Year, self.Month, 1, 0, 0, 0, self.Offset);

    public static DateTimeOffset StartOfYear(this DateTimeOffset self) =>
        new(self.Year, 1, 1, 0, 0, 0, self.Offset);

    public static DateTimeOffset EndOfYear(this DateTimeOffset self) =>
        new(self.Year, 12, 31, 23, 59, 59, 999, self.Offset);
}
