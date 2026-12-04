namespace Updog.Core.Insights;

/// <summary>A dated dollar amount on one of the Home Loan charts.</summary>
public sealed record HomeLoanPoint(DateTimeOffset Date, decimal Amount);

/// <summary>Figures shown on the Home Loan page. Totals and amounts are in dollars.</summary>
/// <param name="TotalDrawdown">Sum of outgoing non-interest transactions (negative, as the API reports them).</param>
/// <param name="TotalRepayments">Sum of incoming transactions.</param>
/// <param name="TotalInterest">Sum of interest transactions (negative, as the API reports them).</param>
/// <param name="BalanceSeries">Running amount owed after each transaction; drawdowns fold into the first point.</param>
/// <param name="InterestSeries">Interest charged per interest transaction (positive).</param>
public sealed record HomeLoanInsights(
    decimal TotalDrawdown,
    decimal TotalRepayments,
    decimal TotalInterest,
    IReadOnlyList<HomeLoanPoint> BalanceSeries,
    IReadOnlyList<HomeLoanPoint> InterestSeries);
