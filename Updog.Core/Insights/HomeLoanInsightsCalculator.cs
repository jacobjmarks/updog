using Updog.Core.Models;

namespace Updog.Core.Insights;

/// <summary>Pure drawdown/repayment/interest totals and balance series behind the Home Loan page.</summary>
public static class HomeLoanInsightsCalculator
{
    private const string InterestType = "Interest";
    private const string DrawdownType = "Drawdown";
    private const string LendersMortgageInsuranceType = "Lenders Mortgage Insurance";

    /// <summary><paramref name="transactions"/> are the home loan account's transactions, oldest first.</summary>
    public static HomeLoanInsights Calculate(IReadOnlyList<TransactionResource> transactions)
    {
        var totalDrawdown = transactions
            .Where(t => t.Attributes.Amount.ValueInBaseUnits < 0
                && t.Attributes.TransactionType != InterestType)
            .Sum(t => t.Attributes.Amount.ValueInBaseUnits) / 100m;

        var totalRepayments = transactions
            .Where(t => t.Attributes.Amount.ValueInBaseUnits > 0)
            .Sum(t => t.Attributes.Amount.ValueInBaseUnits) / 100m;

        var totalInterest = transactions
            .Where(t => t.Attributes.TransactionType == InterestType)
            .Sum(t => t.Attributes.Amount.ValueInBaseUnits) / 100m;

        return new HomeLoanInsights(
            totalDrawdown, totalRepayments, totalInterest, BalanceSeries(transactions), InterestSeries(transactions));
    }

    private static List<HomeLoanPoint> BalanceSeries(IReadOnlyList<TransactionResource> transactions) =>
        transactions
            .Aggregate(new List<(DateTimeOffset Date, decimal Value)>(), (results, t) =>
            {
                var date = t.Attributes.SettledAt ?? t.Attributes.CreatedAt;

                if (t.Attributes.TransactionType == DrawdownType
                || t.Attributes.TransactionType == LendersMortgageInsuranceType)
                {
                    if (results.Count == 0)
                        results.Add(new(date, -t.Attributes.Amount.ValueInBaseUnits));
                    else
                        results[0] = new(date, results[0].Value + -t.Attributes.Amount.ValueInBaseUnits);
                }
                else
                {
                    var value = results.Count == 0
                        ? -t.Attributes.Amount.ValueInBaseUnits
                        : results[results.Count - 1].Value + -t.Attributes.Amount.ValueInBaseUnits;
                    results.Add((date, value));
                }

                return results;
            })
            .Select(d => new HomeLoanPoint(d.Date, d.Value / 100m))
            .ToList();

    private static List<HomeLoanPoint> InterestSeries(IReadOnlyList<TransactionResource> transactions) =>
        transactions
            .Where(t => t.Attributes.TransactionType == InterestType)
            .Select(t => new HomeLoanPoint(
                t.Attributes.SettledAt ?? t.Attributes.CreatedAt,
                -t.Attributes.Amount.ValueInBaseUnits / 100m))
            .ToList();
}
