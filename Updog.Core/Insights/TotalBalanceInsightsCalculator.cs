using Updog.Core.Models;

namespace Updog.Core.Insights;

/// <summary>Pure in/out totals and balance-over-time reconstruction behind the Total Balance insights page.</summary>
public static class TotalBalanceInsightsCalculator
{
    /// <summary>Sum of the balances of every account except the home loan, in cents.</summary>
    public static long CurrentTotalCents(IEnumerable<AccountResource> accounts, string? homeLoanAccountId) =>
        accounts
            .Where(a => a.Id != homeLoanAccountId)
            .Sum(a => (long)a.Attributes.Balance.ValueInBaseUnits);

    /// <summary>
    /// Computes the In/Out totals and balance series for the window [since, until] (days in local time).
    /// <paramref name="transactions"/> must run through to <paramref name="now"/>, not just <paramref name="until"/>:
    /// the balance is reconstructed by walking backwards from <paramref name="currentTotalCents"/>, so every
    /// transaction between the window and today is needed. In/Out totals only reflect the window itself and skip
    /// internal transactions; the balance series walks back every transaction outside the home loan account,
    /// internal or not, because each one really moved money in the total.
    /// A null <paramref name="since"/> starts at the earliest non-internal transaction's day (or today);
    /// a null <paramref name="until"/> ends today.
    /// </summary>
    public static TotalBalanceInsights Calculate(
        IEnumerable<TransactionResource> transactions,
        long currentTotalCents,
        string? homeLoanAccountId,
        DateTimeOffset? since,
        DateTimeOffset? until,
        DateTimeOffset now,
        CancellationToken ct = default)
    {
        var allTransactions = transactions.ToList();
        var relevantTransactions = allTransactions.Where(t => !t.IsInternal(homeLoanAccountId)).ToList();
        var balanceTransactions = allTransactions.Where(t => !IsHomeLoanAccount(t, homeLoanAccountId));

        var today = DateOnly.FromDateTime(now.LocalDateTime);
        var startDay = since.HasValue
            ? DateOnly.FromDateTime(since.Value.LocalDateTime)
            : EarliestDay(relevantTransactions, today);
        var windowEndDay = until.HasValue ? DateOnly.FromDateTime(until.Value.LocalDateTime) : today;
        bool InWindow(DateOnly day) => day >= startDay && day <= windowEndDay;

        var inOut = ComputeInOut(relevantTransactions.Where(t => InWindow(TransactionDay(t))));
        var series = ComputeBalanceSeries(balanceTransactions, currentTotalCents, startDay, today, ct);

        return new TotalBalanceInsights(inOut, [.. series.Where(p => InWindow(p.Day))]);
    }

    /// <summary>Totals money in, out, and net across <paramref name="transactions"/> (callers pre-filter and window them).</summary>
    public static InOutSummary ComputeInOut(IEnumerable<TransactionResource> transactions)
    {
        var inCents = transactions
            .Where(t => t.Attributes.Amount.ValueInBaseUnits > 0)
            .Sum(t => (long)t.Attributes.Amount.ValueInBaseUnits);
        var outCents = transactions
            .Where(t => t.Attributes.Amount.ValueInBaseUnits < 0)
            .Sum(t => (long)Math.Abs(t.Attributes.Amount.ValueInBaseUnits));

        var inCount = transactions.Count(t => t.Attributes.Amount.ValueInBaseUnits > 0);
        var outCount = transactions.Count(t => t.Attributes.Amount.ValueInBaseUnits < 0);

        return new InOutSummary(inCents / 100m, outCents / 100m, (inCents - outCents) / 100m, inCount, outCount);
    }

    /// <summary>
    /// Reconstructs the end-of-day total balance for every day in [<paramref name="startDay"/>,
    /// <paramref name="anchorDay"/>], working backwards from the known current balance. The current
    /// balance (<paramref name="currentTotalCents"/>) is taken to be the balance at the end of
    /// <paramref name="anchorDay"/>; each earlier day's balance is that day-after's balance minus
    /// the day-after's transactions.
    ///
    /// <paramref name="scopedTransactions"/> must be exactly the transactions belonging to the
    /// accounts whose balances make up <paramref name="currentTotalCents"/>. No type filtering is
    /// applied here: every transaction is a real balance movement (both legs of an internal transfer
    /// are present in the full history, so they net out at the total level). Round-ups count too: Up
    /// deducts them with the purchase (see <see cref="TransactionResourceExtensions.BalanceChangeCents"/>).
    /// </summary>
    public static IReadOnlyList<BalancePoint> ComputeBalanceSeries(
        IEnumerable<TransactionResource> scopedTransactions, long currentTotalCents, DateOnly startDay, DateOnly anchorDay, CancellationToken ct = default)
    {
        if (anchorDay < startDay)
            return [];

        var centsByDay = scopedTransactions
            .GroupBy(TransactionDay)
            .ToDictionary(g => g.Key, g => g.Sum(t => t.BalanceChangeCents()));

        var descending = new List<BalancePoint>();
        var running = currentTotalCents;
        for (var day = anchorDay; day >= startDay; day = day.AddDays(-1))
        {
            ct.ThrowIfCancellationRequested();
            descending.Add(new BalancePoint(day, running / 100m));

            // Step back one day: removing this day's movements yields the previous day's closing balance.
            if (centsByDay.TryGetValue(day, out var cents))
                running -= cents;
        }

        descending.Reverse();
        return descending;
    }

    private static DateOnly EarliestDay(IReadOnlyList<TransactionResource> transactions, DateOnly fallback) =>
        transactions.Count == 0 ? fallback : transactions.Min(TransactionDay);

    private static bool IsHomeLoanAccount(TransactionResource t, string? homeLoanAccountId) =>
        homeLoanAccountId is not null && t.Relationships?.Account?.Data?.Id == homeLoanAccountId;

    private static DateOnly TransactionDay(TransactionResource t) =>
        DateOnly.FromDateTime(t.Attributes.CreatedAt.LocalDateTime);
}
