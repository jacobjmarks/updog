using Updog.Core.Insights;
using Updog.Core.Models;
using Updog.Core.Tests.TestData;

namespace Updog.Core.Tests.Insights;

public sealed class TotalBalanceInsightsCalculatorTests
{
    private const string HomeLoan = "home-loan";
    private const string Everyday = "everyday";

    private static readonly DateTimeOffset Now = Local(2024, 6, 15);

    // Days are bucketed in local time, so fixtures are built in local time to be timezone-independent.
    private static DateTimeOffset Local(int year, int month, int day, int hour = 12) =>
        new(new DateTime(year, month, day, hour, 0, 0, DateTimeKind.Local));

    private static TransactionBuilder Txn(int cents, int month, int day) =>
        new TransactionBuilder().Cents(cents).CreatedAt(Local(2024, month, day)).Account(Everyday);

    private static AccountResource Account(string id, int balanceCents) => new()
    {
        Id = id,
        Type = "accounts",
        Attributes = new AccountAttributes
        {
            Balance = new MoneyObject { CurrencyCode = "AUD", Value = "0.00", ValueInBaseUnits = balanceCents },
        },
    };

    private static TotalBalanceInsights Calculate(
        IEnumerable<TransactionResource> transactions,
        long currentTotalCents,
        DateTimeOffset? since = null,
        DateTimeOffset? until = null) =>
        TotalBalanceInsightsCalculator.Calculate(transactions, currentTotalCents, HomeLoan, since, until, Now);

    [Fact]
    public void CurrentTotalCents_SumsAllAccountsExceptHomeLoan()
    {
        AccountResource[] accounts = [Account(Everyday, 150_00), Account("saver", 2_000_00), Account(HomeLoan, -400_000_00)];

        Assert.Equal(215_000, TotalBalanceInsightsCalculator.CurrentTotalCents(accounts, HomeLoan));
    }

    [Fact]
    public void CurrentTotalCents_NoHomeLoan_SumsEverything()
    {
        AccountResource[] accounts = [Account(Everyday, 150_00), Account("saver", -50_00)];

        Assert.Equal(10_000, TotalBalanceInsightsCalculator.CurrentTotalCents(accounts, null));
    }

    [Fact]
    public void ComputeInOut_SumsInAndOutSeparately()
    {
        TransactionResource[] transactions =
        [
            Txn(100_00, 6, 1).Build(),
            Txn(50_50, 6, 2).Build(),
            Txn(-30_25, 6, 3).Build(),
            Txn(0, 6, 4).Build(),
        ];

        var result = TotalBalanceInsightsCalculator.ComputeInOut(transactions);

        Assert.Equal(new InOutSummary(150.50m, 30.25m, 120.25m, 2, 1), result);
    }

    [Fact]
    public void ComputeInOut_NetIsNegativeWhenOutExceedsIn()
    {
        var result = TotalBalanceInsightsCalculator.ComputeInOut([Txn(10_00, 6, 1).Build(), Txn(-25_00, 6, 2).Build()]);

        Assert.Equal(new InOutSummary(10m, 25m, -15m, 1, 1), result);
    }

    [Fact]
    public void ComputeInOut_Empty_IsAllZero()
    {
        Assert.Equal(new InOutSummary(0m, 0m, 0m, 0, 0), TotalBalanceInsightsCalculator.ComputeInOut([]));
    }

    [Fact]
    public void ComputeBalanceSeries_WalksBackwardsFromCurrentBalance()
    {
        TransactionResource[] transactions = [Txn(200_00, 6, 15).Build(), Txn(-50_00, 6, 14).Build()];

        var series = TotalBalanceInsightsCalculator.ComputeBalanceSeries(
            transactions, 1_000_00, new DateOnly(2024, 6, 13), new DateOnly(2024, 6, 15));

        Assert.Equal(
            [
                new BalancePoint(new DateOnly(2024, 6, 13), 850m),
                new BalancePoint(new DateOnly(2024, 6, 14), 800m),
                new BalancePoint(new DateOnly(2024, 6, 15), 1_000m),
            ],
            series);
    }

    [Fact]
    public void ComputeBalanceSeries_SumsMultipleTransactionsOnSameDay()
    {
        TransactionResource[] transactions = [Txn(30_00, 6, 15).Build(), Txn(-10_00, 6, 15).Build()];

        var series = TotalBalanceInsightsCalculator.ComputeBalanceSeries(
            transactions, 500_00, new DateOnly(2024, 6, 14), new DateOnly(2024, 6, 15));

        Assert.Equal([480m, 500m], series.Select(p => p.Balance));
    }

    [Fact]
    public void ComputeBalanceSeries_RoundUpsMoveTheBalanceWithThePurchase()
    {
        // Up lists only the purchase (-$10.00) but also deducts a $0.50 round-up from the balance.
        TransactionResource[] transactions = [Txn(-10_00, 6, 15).RoundUp(-50).Build()];

        var series = TotalBalanceInsightsCalculator.ComputeBalanceSeries(
            transactions, 1_000_00, new DateOnly(2024, 6, 14), new DateOnly(2024, 6, 15));

        Assert.Equal([1_010.50m, 1_000m], series.Select(p => p.Balance));
    }

    [Fact]
    public void ComputeBalanceSeries_SingleDay_ReturnsCurrentBalance()
    {
        var day = new DateOnly(2024, 6, 15);

        var series = TotalBalanceInsightsCalculator.ComputeBalanceSeries([Txn(99_00, 6, 15).Build()], 123_45, day, day);

        Assert.Equal([new BalancePoint(day, 123.45m)], series);
    }

    [Fact]
    public void ComputeBalanceSeries_AnchorBeforeStart_IsEmpty()
    {
        var series = TotalBalanceInsightsCalculator.ComputeBalanceSeries(
            [], 100_00, new DateOnly(2024, 6, 15), new DateOnly(2024, 6, 14));

        Assert.Empty(series);
    }

    [Fact]
    public void ComputeBalanceSeries_CancelledToken_Throws()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.Throws<OperationCanceledException>(() => TotalBalanceInsightsCalculator.ComputeBalanceSeries(
            [], 0, new DateOnly(2024, 6, 1), new DateOnly(2024, 6, 15), cts.Token));
    }

    [Fact]
    public void Calculate_WindowToNow_ReturnsInOutAndAscendingSeries()
    {
        TransactionResource[] transactions = [Txn(200_00, 6, 15).Build(), Txn(-50_00, 6, 14).Build()];

        var result = Calculate(transactions, 1_000_00, since: Local(2024, 6, 13, 0));

        Assert.Equal(new InOutSummary(200m, 50m, 150m, 1, 1), result.InOut);
        Assert.Equal([850m, 800m, 1_000m], result.Balance.Select(p => p.Balance));
        Assert.Equal(new DateOnly(2024, 6, 13), result.Balance[0].Day);
        Assert.Equal(new DateOnly(2024, 6, 15), result.Balance[^1].Day);
    }

    [Fact]
    public void Calculate_UntilInThePast_TrimsSeriesAndInOutButStillAnchorsToToday()
    {
        TransactionResource[] transactions = [Txn(200_00, 6, 15).Build(), Txn(-50_00, 6, 14).Build()];

        var result = Calculate(transactions, 1_000_00, since: Local(2024, 6, 13, 0), until: Local(2024, 6, 14, 23));

        Assert.Equal(new InOutSummary(0m, 50m, -50m, 0, 1), result.InOut);
        Assert.Equal([850m, 800m], result.Balance.Select(p => p.Balance));
    }

    [Fact]
    public void Calculate_TransactionsBeforeSince_AreExcludedFromInOut()
    {
        var result = Calculate([Txn(500_00, 6, 12).Build()], 1_000_00, since: Local(2024, 6, 13, 0));

        Assert.Equal(new InOutSummary(0m, 0m, 0m, 0, 0), result.InOut);
        Assert.Equal([1_000m, 1_000m, 1_000m], result.Balance.Select(p => p.Balance));
    }

    [Fact]
    public void Calculate_NoSince_StartsAtEarliestTransactionDay()
    {
        TransactionResource[] transactions = [Txn(30_00, 6, 12).Build(), Txn(-10_00, 6, 10).Build()];

        var result = Calculate(transactions, 500_00);

        Assert.Equal(new InOutSummary(30m, 10m, 20m, 1, 1), result.InOut);
        Assert.Equal(new DateOnly(2024, 6, 10), result.Balance[0].Day);
        Assert.Equal([470m, 470m, 500m, 500m, 500m, 500m], result.Balance.Select(p => p.Balance));
    }

    [Fact]
    public void Calculate_Empty_NoSince_IsSingleDayAtCurrentBalance()
    {
        var result = Calculate([], 250_00);

        Assert.Equal(new InOutSummary(0m, 0m, 0m, 0, 0), result.InOut);
        Assert.Equal([new BalancePoint(new DateOnly(2024, 6, 15), 250m)], result.Balance);
    }

    [Fact]
    public void Calculate_InternalTransactions_AreExcludedFromInOutButStillMoveTheBalance()
    {
        TransactionResource[] transactions =
        [
            Txn(100_00, 6, 15).Build(),
            Txn(-40_00, 6, 15).Type(TransactionTypes.Transfer).Build(),
            Txn(5_00, 6, 15).Type(TransactionTypes.Interest).Build(),
            Txn(-900_00, 6, 15).Account(HomeLoan).Build(),
        ];

        var result = Calculate(transactions, 1_000_00, since: Local(2024, 6, 14, 0));

        Assert.Equal(new InOutSummary(100m, 0m, 100m, 1, 0), result.InOut);
        // Home loan movements are not part of the total; the other three are (100 - 40 + 5).
        Assert.Equal([935m, 1_000m], result.Balance.Select(p => p.Balance));
    }

    [Fact]
    public void ComputeBalanceSeries_BucketsDaysInLocalTime()
    {
        var createdAt = new DateTimeOffset(2024, 6, 15, 23, 30, 0, TimeSpan.FromHours(14));
        var localDay = DateOnly.FromDateTime(createdAt.LocalDateTime);

        var series = TotalBalanceInsightsCalculator.ComputeBalanceSeries(
            [new TransactionBuilder().Cents(200_00).CreatedAt(createdAt).Build()],
            1_000_00, localDay.AddDays(-1), localDay.AddDays(1));

        Assert.Equal([800m, 1_000m, 1_000m], series.Select(p => p.Balance));
    }

    [Fact]
    public void Calculate_TransferToHomeLoan_CountsAsExternalOutflow()
    {
        TransactionResource[] transactions =
        [
            Txn(-300_00, 6, 15).Type(TransactionTypes.Transfer).TransferAccount(HomeLoan).Build(),
        ];

        var result = Calculate(transactions, 1_000_00, since: Local(2024, 6, 14, 0));

        Assert.Equal(new InOutSummary(0m, 300m, -300m, 0, 1), result.InOut);
        Assert.Equal([1_300m, 1_000m], result.Balance.Select(p => p.Balance));
    }
}
