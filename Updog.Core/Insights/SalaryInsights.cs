namespace Updog.Core.Insights;

/// <summary>One flow in the salary Sankey: <paramref name="Source"/> to <paramref name="Target"/> carrying
/// <paramref name="Cents"/>. Node names embed their amount and double as the chart's node identity; distinct nodes
/// with equal labels are kept apart with invisible zero-width spaces.</summary>
public sealed record SalaryFlowEdge(string Source, string Target, long Cents);

/// <summary>Totals and Sankey flows for the span from one salary payment to the next (or to "now").</summary>
/// <param name="PeriodNumber">1 = the current (most recent) period.</param>
/// <param name="Start">Timestamp of the salary payment that opens the period.</param>
/// <param name="EndExclusive">Timestamp of the next salary payment, or "now" for period 1.</param>
public sealed record SalaryPeriodInsights(
    int PeriodNumber,
    DateTimeOffset Start,
    DateTimeOffset EndExclusive,
    long SalaryIncomeCents,
    long OtherIncomeRawCents,
    long OtherIncomeIncludedCents,
    long TotalSpentCents,
    long RemainingCents,
    IReadOnlyList<SalaryFlowEdge> Edges);
