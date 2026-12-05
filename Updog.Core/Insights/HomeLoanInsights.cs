namespace Updog.Core.Insights;

/// <summary>A dated dollar amount on one of the Home Loan charts.</summary>
public sealed record HomeLoanPoint(DateTimeOffset Date, decimal Amount);

/// <summary>Figures shown on the Home Loan page. Totals and amounts are in dollars.</summary>
/// <param name="TotalDrawdown">Total borrowed: outgoing transactions other than interest and redraws (positive).</param>
/// <param name="TotalRepayments">Incoming transactions less redraws (positive).</param>
/// <param name="TotalInterest">Total interest charged (positive).</param>
/// <param name="BalanceSeries">Running amount owed after each transaction; the opening drawdowns/LMI fold into the first point.</param>
/// <param name="InterestSeries">Interest charged per interest transaction (positive).</param>
public sealed record HomeLoanInsights(
    decimal TotalDrawdown,
    decimal TotalRepayments,
    decimal TotalInterest,
    IReadOnlyList<HomeLoanPoint> BalanceSeries,
    IReadOnlyList<HomeLoanPoint> InterestSeries);
