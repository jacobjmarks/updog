using System.Globalization;
using Updog.Core.Insights;
using Updog.Core.Models;
using Updog.Core.Tests.TestData;

namespace Updog.Core.Tests.Insights;

public sealed class SalaryInsightsCalculatorTests
{
    private const string HomeLoan = "home-loan";
    private const string Spending = "spending";

    private static readonly CultureInfo AuCulture = new("en-AU");
    private static readonly DateTimeOffset Day0 = new(2024, 1, 1, 9, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Now = Day0.AddDays(40);

    private static DateTimeOffset Day(int days) => Day0.AddDays(days);

    private static TransactionResource Salary(int day, int cents = 300_000) =>
        new TransactionBuilder().Type(TransactionTypes.Salary).Cents(cents).CreatedAt(Day(day)).Build();

    private static TransactionBuilder Tx(int day, int cents) => new TransactionBuilder().Cents(cents).CreatedAt(Day(day));

    private static CategoryResource Cat(string id, string name, string? parentId = null) => new()
    {
        Id = id,
        Type = "categories",
        Attributes = new CategoryAttributes { Name = name },
        Relationships = parentId is null
            ? null
            : new CategoryRelationships
            {
                Parent = new CategoryParentRelationship
                {
                    Data = new CategoryResourceIdentifier { Type = "categories", Id = parentId },
                },
            },
    };

    private static IReadOnlyList<SalaryPeriodInsights> Calculate(
        IEnumerable<TransactionResource> transactions,
        CategoryResource[]? categories = null,
        bool includeOtherIncome = true,
        string? homeLoanAccountId = HomeLoan)
    {
        // Node labels use current-culture currency formatting; the app runs as en-AU.
        CultureInfo.CurrentCulture = AuCulture;
        var byId = (categories ?? []).ToDictionary(c => c.Id);
        return SalaryInsightsCalculator.Calculate(transactions, byId, homeLoanAccountId, includeOtherIncome, Now);
    }

    private static string Node(string label, long cents) => $"{label} ({(cents / 100m).ToString("C2", AuCulture)})";

    private static SalaryFlowEdge Edge(string source, string target, long cents) => new(source, target, cents);

    [Fact]
    public void NoPositiveSalaryTransaction_ReturnsNoPeriods()
    {
        var periods = Calculate(
        [
            Tx(1, 50_000).Type(TransactionTypes.Deposit).Build(),
            Tx(2, -10_000).Type(TransactionTypes.Salary).Build(),
        ]);

        Assert.Empty(periods);
    }

    [Fact]
    public void SalaryDetection_IsCaseInsensitive()
    {
        var periods = Calculate([Tx(1, 100_000).Type("SALARY").Build()]);

        var period = Assert.Single(periods);
        Assert.Equal(100_000, period.SalaryIncomeCents);
        Assert.Equal(0, period.OtherIncomeRawCents);
    }

    [Fact]
    public void Periods_AreNewestFirst_CappedAtThree_AndBoundedBySalaryPayments()
    {
        var periods = Calculate(
        [
            Salary(0, 100_000),
            Salary(14, 200_000),
            Salary(28, 300_000),
            Salary(35, 400_000),
        ]);

        Assert.Equal([1, 2, 3], periods.Select(p => p.PeriodNumber));
        Assert.Equal([Day(35), Day(28), Day(14)], periods.Select(p => p.Start));
        Assert.Equal([Now, Day(35), Day(28)], periods.Select(p => p.EndExclusive));
        Assert.Equal([400_000, 300_000, 200_000], periods.Select(p => p.SalaryIncomeCents));
    }

    [Fact]
    public void PeriodBoundary_TransactionAtSalaryInstantBelongsToTheNewerPeriod()
    {
        var periods = Calculate(
        [
            Salary(0),
            Salary(14),
            Tx(14, -1_000).Build(), // same instant as 2nd salary: newer period
            Tx(13, -2_000).Build(), // just before: older period
            Tx(-5, -4_000).Build(), // before first salary: in no period
            Tx(45, -8_000).Build(), // after "now": in no period
        ]);

        Assert.Equal(2, periods.Count);
        Assert.Equal(1_000, periods[0].TotalSpentCents);
        Assert.Equal(2_000, periods[1].TotalSpentCents);
    }

    [Fact]
    public void IncludeOtherIncome_On_SplitsFlowsProportionallyAndSumsExactly()
    {
        var categories = new[] { Cat("good-life", "Good Life"), Cat("restaurants", "Restaurants", "good-life") };
        var periods = Calculate(
        [
            Salary(28, 300_000),
            Tx(29, 50_000).Type(TransactionTypes.Deposit).Build(),
            Tx(30, -100_000).Category("restaurants").ParentCategory("good-life").Build(),
        ], categories);

        var period = Assert.Single(periods);
        Assert.Equal(300_000, period.SalaryIncomeCents);
        Assert.Equal(50_000, period.OtherIncomeRawCents);
        Assert.Equal(50_000, period.OtherIncomeIncludedCents);
        Assert.Equal(100_000, period.TotalSpentCents);
        Assert.Equal(250_000, period.RemainingCents);

        var salaryNode = Node("Income (Salary)", 300_000);
        var otherNode = Node("Income (Other)", 50_000);
        var spentNode = Node("Spent", 100_000);
        var unspentNode = Node("Unspent", 250_000);
        var parentNode = Node("Good Life", 100_000);

        // 100_000 * 6/7 = 85_714.28..; 250_000 * 6/7 = 214_285.71..: shares round but still total exactly.
        Assert.Equal(
        [
            Edge(salaryNode, spentNode, 85_714),
            Edge(salaryNode, unspentNode, 214_286),
            Edge(otherNode, spentNode, 14_286),
            Edge(otherNode, unspentNode, 35_714),
            Edge(spentNode, parentNode, 100_000),
            Edge(parentNode, Node("Restaurants", 100_000), 100_000),
        ], period.Edges.ToArray());

        var intoSpent = period.Edges.Where(e => e.Target == spentNode).Sum(e => e.Cents);
        var intoUnspent = period.Edges.Where(e => e.Target == unspentNode).Sum(e => e.Cents);
        Assert.Equal(100_000, intoSpent);
        Assert.Equal(250_000, intoUnspent);
    }

    [Fact]
    public void IncludeOtherIncome_Off_ExcludesOtherIncomeFromFlowsButReportsRawAmount()
    {
        var periods = Calculate(
        [
            Salary(28, 300_000),
            Tx(29, 50_000).Type(TransactionTypes.Deposit).Build(),
            Tx(30, -100_000).Build(),
        ], includeOtherIncome: false);

        var period = Assert.Single(periods);
        Assert.Equal(50_000, period.OtherIncomeRawCents);
        Assert.Equal(0, period.OtherIncomeIncludedCents);
        Assert.Equal(200_000, period.RemainingCents);

        var salaryNode = Node("Income (Salary)", 300_000);
        Assert.Equal(
        [
            Edge(salaryNode, Node("Spent", 100_000), 100_000),
            Edge(salaryNode, Node("Unspent", 200_000), 200_000),
            Edge(Node("Spent", 100_000), Node("Uncategorized", 100_000), 100_000),
        ], period.Edges.ToArray());
    }

    [Fact]
    public void InternalTransactions_AreExcluded_ButTransfersIntoHomeLoanCountAsSpending()
    {
        var periods = Calculate(
        [
            Salary(28, 300_000),
            Tx(29, -10_000).Type(TransactionTypes.Transfer).Account(Spending).TransferAccount("savings").Build(),
            Tx(29, 20_000).Type(TransactionTypes.Transfer).Account(Spending).TransferAccount("savings").Build(),
            Tx(29, -30_000).Type(TransactionTypes.Interest).Account(Spending).Build(),
            Tx(29, -40_000).Type("Card Purchase").Account(HomeLoan).Build(),
            Tx(30, -5_000).Type(TransactionTypes.Transfer).Account(Spending).TransferAccount(HomeLoan).Build(),
            Tx(30, -700).Type("Card Purchase").Account(Spending).Build(),
        ]);

        var period = Assert.Single(periods);
        Assert.Equal(0, period.OtherIncomeRawCents);
        Assert.Equal(5_700, period.TotalSpentCents);
        Assert.Equal(294_300, period.RemainingCents);
    }

    [Fact]
    public void UncategorisedBucket_CollectsMissingAndUnknownCategories()
    {
        var periods = Calculate(
        [
            Salary(28, 100_000),
            Tx(29, -1_500).Build(),
            Tx(29, -2_500).Category("deleted-category").Build(),
            Tx(30, -6_000).Category("groceries").Build(),
        ], [Cat("groceries", "Groceries")]);

        var period = Assert.Single(periods);
        var spentNode = Node("Spent", 10_000);
        Assert.Equal(
        [
            Edge(Node("Income (Salary)", 100_000), spentNode, 10_000),
            Edge(Node("Income (Salary)", 100_000), Node("Unspent", 90_000), 90_000),
            Edge(spentNode, Node("Groceries", 6_000), 6_000),
            Edge(spentNode, Node("Uncategorized", 4_000), 4_000),
        ], period.Edges.ToArray());
    }

    [Fact]
    public void CategoryParent_ComesFromTransactionParentOrFallsBackToCategoryParentThenSelf()
    {
        var categories = new[]
        {
            Cat("home", "Home"),
            Cat("rent", "Rent", "home"),
            Cat("orphan", "Orphan", "missing-parent"),
            Cat("txn-parent", "Txn Parent"),
        };

        var periods = Calculate(
        [
            Salary(28, 100_000),
            Tx(29, -1_000).Category("rent").Build(),
            Tx(29, -2_000).Category("orphan").Build(),
            Tx(29, -4_000).Category("rent").ParentCategory("txn-parent").Build(),
        ], categories);

        var period = Assert.Single(periods);
        var spentNode = Node("Spent", 7_000);
        Assert.Equal(
        [
            Edge(Node("Income (Salary)", 100_000), spentNode, 7_000),
            Edge(Node("Income (Salary)", 100_000), Node("Unspent", 93_000), 93_000),
            Edge(spentNode, Node("Home", 1_000), 1_000),
            Edge(Node("Home", 1_000), Node("Rent", 1_000), 1_000),
            Edge(spentNode, Node("Orphan", 2_000), 2_000), // unresolvable parent: category is its own parent (self-loop dropped)
            Edge(spentNode, Node("Txn Parent", 4_000), 4_000),
            Edge(Node("Txn Parent", 4_000), Node("Rent", 4_000), 4_000),
        ], period.Edges.ToArray());
    }

    [Fact]
    public void Unspent_IsIncomeMinusSpend_AndNeverNegativeInFlows()
    {
        var underspent = Assert.Single(Calculate([Salary(28, 100_000), Tx(29, -25_000).Build()]));
        Assert.Equal(75_000, underspent.RemainingCents);
        Assert.Contains(Edge(Node("Income (Salary)", 100_000), Node("Unspent", 75_000), 75_000), underspent.Edges);

        var overspent = Assert.Single(Calculate([Salary(28, 100_000), Tx(29, -150_000).Build()]));
        Assert.Equal(-50_000, overspent.RemainingCents);
        Assert.Equal(150_000, overspent.TotalSpentCents);
        Assert.Contains(Edge(Node("Income (Salary)", 100_000), Node("Spent", 100_000), 100_000), overspent.Edges);
        Assert.Contains(Edge(Node("Income (Salary)", 100_000), Node("Unspent", 0), 0), overspent.Edges);
    }

    [Fact]
    public void Overspend_ScalesCategoriesDownWithoutLosingCents()
    {
        var categories = new[] { Cat("cat-a", "A"), Cat("cat-b", "B"), Cat("cat-c", "C") };
        var periods = Calculate(
        [
            Salary(28, 100_000),
            Tx(29, -50_000).Category("cat-a").Build(),
            Tx(29, -50_000).Category("cat-b").Build(),
            Tx(29, -50_000).Category("cat-c").Build(),
        ], categories);

        var period = Assert.Single(periods);
        var spentNode = Node("Spent", 100_000);

        // 33_333.33 each: the spare cent goes to the first key on equal remainders.
        Assert.Equal(
        [
            Edge(Node("Income (Salary)", 100_000), spentNode, 100_000),
            Edge(Node("Income (Salary)", 100_000), Node("Unspent", 0), 0),
            Edge(spentNode, Node("A", 33_334), 33_334),
            Edge(spentNode, Node("B", 33_333), 33_333),
            Edge(spentNode, Node("C", 33_333), 33_333),
        ], period.Edges.ToArray());
    }

    [Fact]
    public void Overspend_KeepsTinyUncategorisedBucketVisibleByTakingACentFromTheLargestCategory()
    {
        var periods = Calculate(
        [
            Salary(28, 10_000),
            Tx(29, -99_999).Category("big").Build(),
            Tx(29, -1).Build(),
        ], [Cat("big", "Big")]);

        var period = Assert.Single(periods);
        var spentNode = Node("Spent", 10_000);
        Assert.Equal(
        [
            Edge(Node("Income (Salary)", 10_000), spentNode, 10_000),
            Edge(Node("Income (Salary)", 10_000), Node("Unspent", 0), 0),
            Edge(spentNode, Node("Big", 9_999), 9_999),
            Edge(spentNode, Node("Uncategorized", 1), 1),
        ], period.Edges.ToArray());
    }

    [Fact]
    public void ProportionalShares_NeverOvercountWhenBothSourcesWouldRoundUp()
    {
        // 1 cent spent across two 1-cent sources: exact shares are half a cent each.
        var periods = Calculate(
        [
            Salary(28, 1),
            Tx(29, 1).Type(TransactionTypes.Deposit).Build(),
            Tx(30, -1).Build(),
        ]);

        var period = Assert.Single(periods);
        var spentNode = Node("Spent", 1);
        Assert.Equal(1, period.Edges.Where(e => e.Target == spentNode).Sum(e => e.Cents));
        Assert.Equal(1, period.Edges.Where(e => e.Target == Node("Unspent", 1)).Sum(e => e.Cents));
    }

    [Fact]
    public void SalaryPaymentsAtTheSameInstant_OpenOnePeriodTogether()
    {
        var periods = Calculate(
        [
            Salary(0, 100_000),
            Salary(14, 200_000),
            Salary(14, 50_000),
            Tx(15, -1_000).Build(),
        ]);

        Assert.Equal(2, periods.Count);
        Assert.Equal([Day(14), Day(0)], periods.Select(p => p.Start));
        Assert.Equal([250_000, 100_000], periods.Select(p => p.SalaryIncomeCents));
        Assert.Equal(1_000, periods[0].TotalSpentCents);
    }

    [Fact]
    public void CategoriesWithTheSameNameAndAmount_StayDistinctNodes()
    {
        var categories = new[] { Cat("a", "Same"), Cat("b", "Same") };
        var periods = Calculate(
        [
            Salary(28, 100_000),
            Tx(29, -5_000).Category("a").Build(),
            Tx(29, -5_000).Category("b").Build(),
        ], categories);

        var period = Assert.Single(periods);
        var spentNode = Node("Spent", 10_000);
        var categoryTargets = period.Edges.Where(e => e.Source == spentNode).Select(e => e.Target).ToList();

        Assert.Equal(2, categoryTargets.Distinct().Count());
        Assert.All(categoryTargets, t => Assert.StartsWith(Node("Same", 5_000), t));
    }
}
