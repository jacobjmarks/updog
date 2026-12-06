namespace Updog.Core.Models;

/// <summary>A day's worth of transactions, with their summed amounts (round-ups excluded, like spending totals).</summary>
public sealed record TransactionDayGroup(DateOnly Date, IReadOnlyList<TransactionResource> Transactions, long TotalCents);

/// <summary>Pure helpers for presenting a transaction.</summary>
public static class TransactionDisplay
{
    public static bool IsPending(this TransactionResource transaction) =>
        transaction.Attributes.Status == TransactionStatuses.Held;

    /// <summary>Spending is the common case, so outgoing amounts carry no sign and only money in is marked with "+".</summary>
    public static string AmountText(this TransactionResource transaction)
    {
        var amount = transaction.Attributes.Amount;
        var text = amount.ToDisplayString().TrimStart('-');
        return amount.ValueInBaseUnits > 0 ? "+" + text : text;
    }

    /// <summary>The first letter or digit of the description, upper-cased, for avatars; "?" when there is none.</summary>
    public static string Initial(this TransactionResource transaction)
    {
        var first = (transaction.Attributes.Description ?? "").FirstOrDefault(char.IsLetterOrDigit);
        return first == default ? "?" : char.ToUpperInvariant(first).ToString();
    }

    /// <summary>The raw statement text with runs of spaces collapsed, or null when absent or merely repeating
    /// <see cref="TransactionAttributes.Description"/>.</summary>
    public static string? DistinctRawText(this TransactionResource transaction)
    {
        var raw = transaction.Attributes.RawText;
        if (string.IsNullOrWhiteSpace(raw))
            return null;

        var collapsed = string.Join(' ', raw.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));
        return string.Equals(collapsed, transaction.Attributes.Description?.Trim(), StringComparison.OrdinalIgnoreCase)
            ? null
            : collapsed;
    }

    /// <summary>Groups by local calendar day, keeping the input's order (days and transactions within them).</summary>
    public static List<TransactionDayGroup> GroupByDay(IEnumerable<TransactionResource> transactions)
    {
        var order = new List<DateOnly>();
        var buckets = new Dictionary<DateOnly, List<TransactionResource>>();

        foreach (var transaction in transactions)
        {
            var day = DateOnly.FromDateTime(transaction.Attributes.CreatedAt.LocalDateTime);
            if (!buckets.TryGetValue(day, out var bucket))
            {
                bucket = [];
                buckets[day] = bucket;
                order.Add(day);
            }

            bucket.Add(transaction);
        }

        return [.. order.Select(day => new TransactionDayGroup(
            day, buckets[day], buckets[day].Sum(t => (long)t.Attributes.Amount.ValueInBaseUnits)))];
    }
}
