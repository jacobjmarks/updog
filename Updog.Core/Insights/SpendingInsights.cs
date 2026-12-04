using Updog.Core.Models;

namespace Updog.Core.Insights;

/// <summary>A top-level spending grouping shown as one series of the stacked chart.</summary>
public sealed record SpendingBucketDefinition(string Key, string DisplayName, string ColorHex);

/// <summary>Spend per month (dollars, positive) for one <see cref="SpendingBucketDefinition"/>; index-aligned with
/// <see cref="SpendingInsights.Months"/>.</summary>
public sealed record SpendingBucketSeries(SpendingBucketDefinition Bucket, IReadOnlyList<decimal> MonthlyTotals);

/// <summary>Spending shown on the Spending insights page.</summary>
/// <param name="Transactions">Filtered outgoing transactions, newest first.</param>
/// <param name="Months">First day of each month in the chart range, ascending.</param>
/// <param name="Series">One entry per bucket, in <see cref="SpendingInsightsCalculator.Buckets"/> order.</param>
/// <param name="TotalSpent">Spend within <paramref name="Months"/>, in dollars.</param>
public sealed record SpendingInsights(
    IReadOnlyList<TransactionResource> Transactions,
    IReadOnlyList<DateOnly> Months,
    IReadOnlyList<SpendingBucketSeries> Series,
    decimal TotalSpent,
    decimal MonthlyAverage,
    bool HasAnySpending);
