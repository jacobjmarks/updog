using Updog.Core.Models;

namespace Updog.Core.Insights;

/// <summary>Pure drawdown/repayment/interest totals and balance series behind the Home Loan page.</summary>
public static class HomeLoanInsightsCalculator
{
    private const string InterestType = "Interest";
    private const string DrawdownType = "Drawdown";
    private const string LendersMortgageInsuranceType = "Lenders Mortgage Insurance";
    private const string RedrawType = "Redraw";

    /// <summary><paramref name="transactions"/> are the home loan account's transactions, oldest first.
    /// Redraws take back money already repaid, so they reduce repayments rather than count as drawdown.</summary>
    public static HomeLoanInsights Calculate(IReadOnlyList<TransactionResource> transactions)
    {
        var totalDrawdown = -transactions
            .Where(t => t.Attributes.Amount.ValueInBaseUnits < 0
                && t.Attributes.TransactionType is not (InterestType or RedrawType))
            .Sum(t => t.Attributes.Amount.ValueInBaseUnits) / 100m;

        var totalRepayments = transactions
            .Where(t => t.Attributes.Amount.ValueInBaseUnits > 0 || t.Attributes.TransactionType == RedrawType)
            .Sum(t => t.Attributes.Amount.ValueInBaseUnits) / 100m;

        var totalInterest = -transactions
            .Where(t => t.Attributes.TransactionType == InterestType)
            .Sum(t => t.Attributes.Amount.ValueInBaseUnits) / 100m;

        return new HomeLoanInsights(
            totalDrawdown, totalRepayments, totalInterest, BalanceSeries(transactions), InterestSeries(transactions));
    }

    /// <summary>Running amount owed after each transaction. Drawdowns and LMI before any other transaction are
    /// the loan's opening balance and fold into a single point dated at the first of them; later ones are
    /// ordinary points.</summary>
    private static List<HomeLoanPoint> BalanceSeries(IReadOnlyList<TransactionResource> transactions)
    {
        var points = new List<HomeLoanPoint>();
        var owedCents = 0m;
        var inOpening = true;

        foreach (var t in transactions)
        {
            owedCents -= t.Attributes.Amount.ValueInBaseUnits;
            var date = t.Attributes.SettledAt ?? t.Attributes.CreatedAt;

            var isDrawdown = t.Attributes.TransactionType is DrawdownType or LendersMortgageInsuranceType;
            if (inOpening && isDrawdown && points.Count > 0)
            {
                points[0] = new HomeLoanPoint(points[0].Date, owedCents / 100m);
                continue;
            }

            inOpening &= isDrawdown;
            points.Add(new HomeLoanPoint(date, owedCents / 100m));
        }

        return points;
    }

    private static List<HomeLoanPoint> InterestSeries(IReadOnlyList<TransactionResource> transactions) =>
        transactions
            .Where(t => t.Attributes.TransactionType == InterestType)
            .Select(t => new HomeLoanPoint(
                t.Attributes.SettledAt ?? t.Attributes.CreatedAt,
                -t.Attributes.Amount.ValueInBaseUnits / 100m))
            .ToList();
}
