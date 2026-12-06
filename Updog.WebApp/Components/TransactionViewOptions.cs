namespace Updog.WebApp.Components;

public enum TransactionViewStyle
{
    /// <summary>Roomy: a card per day, with the category, tags, message and note on the row.</summary>
    Default,
    /// <summary>Dense: one aligned line per transaction (message and note on a second line when present).</summary>
    Compact,
}

/// <param name="GroupByDay">Insert a header with the day's date and net total before each day's transactions.</param>
public sealed record TransactionViewOptions(TransactionViewStyle Style = TransactionViewStyle.Default, bool GroupByDay = true);
