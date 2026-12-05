using Updog.Core.Insights;
using Updog.Core.Models;
using Updog.Core.Tests.TestData;

namespace Updog.Core.Tests.Insights;

public sealed class HomeLoanInsightsCalculatorTests
{
    private static DateTimeOffset Day(int month, int day) => new(2024, month, day, 0, 0, 0, TimeSpan.Zero);

    private static TransactionBuilder Txn(string type, int cents, int month, int day) =>
        new TransactionBuilder().Type(type).Cents(cents).CreatedAt(Day(month, day));

    private static List<TransactionResource> Loan() =>
    [
        Txn(TransactionTypes.Drawdown, -500_000_00, 1, 1).Build(),
        Txn(TransactionTypes.LendersMortgageInsurance, -5_000_00, 1, 2).Build(),
        Txn(TransactionTypes.Interest, -1_000_00, 2, 1).Build(),
        Txn(TransactionTypes.Transfer, 2_500_00, 2, 5).Build(),
        Txn(TransactionTypes.Interest, -990_00, 3, 1).Build(),
    ];

    [Fact]
    public void Calculate_TotalsSplitDrawdownRepaymentsAndInterest()
    {
        var result = HomeLoanInsightsCalculator.Calculate(Loan());

        Assert.Equal(505_000m, result.TotalDrawdown);
        Assert.Equal(2_500m, result.TotalRepayments);
        Assert.Equal(1_990m, result.TotalInterest);
    }

    [Fact]
    public void Calculate_BalanceSeries_FoldsOpeningDrawdownsIntoFirstPointThenAccumulates()
    {
        var result = HomeLoanInsightsCalculator.Calculate(Loan());

        Assert.Equal(
            [
                new HomeLoanPoint(Day(1, 1), 505_000m),
                new HomeLoanPoint(Day(2, 1), 506_000m),
                new HomeLoanPoint(Day(2, 5), 503_500m),
                new HomeLoanPoint(Day(3, 1), 504_490m),
            ],
            result.BalanceSeries);
    }

    [Fact]
    public void Calculate_LaterDrawdownAndLmi_AreOwnPointsAndKeepEarlierPointsIntact()
    {
        var result = HomeLoanInsightsCalculator.Calculate(
        [
            Txn(TransactionTypes.Drawdown, -100_000_00, 1, 1).Build(),
            Txn(TransactionTypes.Transfer, 1_000_00, 1, 8).Build(),
            Txn(TransactionTypes.Drawdown, -20_000_00, 2, 1).Build(),
            Txn(TransactionTypes.LendersMortgageInsurance, -500_00, 2, 2).Build(),
        ]);

        Assert.Equal(
            [
                new HomeLoanPoint(Day(1, 1), 100_000m),
                new HomeLoanPoint(Day(1, 8), 99_000m),
                new HomeLoanPoint(Day(2, 1), 119_000m),
                new HomeLoanPoint(Day(2, 2), 119_500m),
            ],
            result.BalanceSeries);
        Assert.Equal(120_500m, result.TotalDrawdown);
    }

    [Fact]
    public void Calculate_InterestSeries_IsPositiveInterestChargesInOrder()
    {
        var result = HomeLoanInsightsCalculator.Calculate(Loan());

        Assert.Equal([new HomeLoanPoint(Day(2, 1), 1_000m), new HomeLoanPoint(Day(3, 1), 990m)], result.InterestSeries);
    }

    [Fact]
    public void Calculate_Empty_IsAllZeroAndNoPoints()
    {
        var result = HomeLoanInsightsCalculator.Calculate([]);

        Assert.Equal(0m, result.TotalDrawdown);
        Assert.Equal(0m, result.TotalRepayments);
        Assert.Equal(0m, result.TotalInterest);
        Assert.Empty(result.BalanceSeries);
        Assert.Empty(result.InterestSeries);
    }

    [Fact]
    public void Calculate_SingleDrawdown_IsOneBalancePointAndNoInterest()
    {
        var result = HomeLoanInsightsCalculator.Calculate([Txn(TransactionTypes.Drawdown, -250_000_50, 1, 1).Build()]);

        Assert.Equal([new HomeLoanPoint(Day(1, 1), 250_000.50m)], result.BalanceSeries);
        Assert.Equal(250_000.50m, result.TotalDrawdown);
        Assert.Equal(0m, result.TotalRepayments);
        Assert.Equal(0m, result.TotalInterest);
        Assert.Empty(result.InterestSeries);
    }

    [Fact]
    public void Calculate_NoInterest_RepaymentsReduceBalance()
    {
        var result = HomeLoanInsightsCalculator.Calculate(
        [
            Txn(TransactionTypes.Drawdown, -100_000_00, 1, 1).Build(),
            Txn(TransactionTypes.Transfer, 1_000_00, 1, 8).Build(),
            Txn(TransactionTypes.Transfer, 1_000_00, 1, 15).Build(),
        ]);

        Assert.Equal([100_000m, 99_000m, 98_000m], result.BalanceSeries.Select(p => p.Amount));
        Assert.Empty(result.InterestSeries);
        Assert.Equal(2_000m, result.TotalRepayments);
    }

    [Fact]
    public void Calculate_PrefersSettledAtOverCreatedAt()
    {
        var settled = Txn(TransactionTypes.Interest, -10_00, 2, 1).SettledAt(Day(2, 3)).Build();

        var result = HomeLoanInsightsCalculator.Calculate([settled]);

        Assert.Equal(Day(2, 3), result.InterestSeries.Single().Date);
        Assert.Equal(Day(2, 3), result.BalanceSeries.Single().Date);
    }

    [Fact]
    public void Calculate_LeadingNonDrawdown_StartsBalanceFromItsOwnAmount()
    {
        var result = HomeLoanInsightsCalculator.Calculate([Txn(TransactionTypes.Interest, -10_00, 2, 1).Build(), Txn(TransactionTypes.Transfer, 4_00, 2, 2).Build()]);

        Assert.Equal([10m, 6m], result.BalanceSeries.Select(p => p.Amount));
    }

    [Fact]
    public void Calculate_Redraw_ReducesRepaymentsInsteadOfCountingAsDrawdown()
    {
        var result = HomeLoanInsightsCalculator.Calculate(
        [
            Txn(TransactionTypes.Drawdown, -100_000_00, 1, 1).Build(),
            Txn(TransactionTypes.ScheduledTransfer, 1_000_00, 1, 8).Build(),
            Txn(TransactionTypes.Redraw, -300_00, 1, 9).Build(),
        ]);

        Assert.Equal(100_000m, result.TotalDrawdown);
        Assert.Equal(700m, result.TotalRepayments);
        Assert.Equal([100_000m, 99_000m, 99_300m], result.BalanceSeries.Select(p => p.Amount));
    }
}
