namespace Updog.Core.Insights;

/// <summary>Totals of external money in vs out over a period. Amounts are in dollars.</summary>
public sealed record InOutSummary(decimal TotalIn, decimal TotalOut, decimal Net, int InCount, int OutCount);

/// <summary>Total balance at the end of a given day. Amount is in dollars.</summary>
public sealed record BalancePoint(DateOnly Day, decimal Balance);

/// <summary>Figures shown on the Total Balance insights page.</summary>
/// <param name="InOut">In/out totals over the selected window only.</param>
/// <param name="Balance">End-of-day balances within the selected window, ascending by day.</param>
public sealed record TotalBalanceInsights(InOutSummary InOut, IReadOnlyList<BalancePoint> Balance);
