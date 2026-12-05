using Updog.Core.Insights;
using Updog.Core.Models;
using Updog.Core.Tests.TestData;

namespace Updog.Core.Tests.Insights;

public sealed class SpendingInsightsCalculatorTests
{
    private const string HomeLoan = "home-loan";

    private static readonly DateTimeOffset Now = Local(2024, 6, 15);
    private static readonly DateTimeOffset JanFirst = Local(2024, 1, 1);

    // Months are bucketed in local time, so fixtures are built in local time to be timezone-independent.
    private static DateTimeOffset Local(int year, int month, int day, int hour = 12) =>
        new(new DateTime(year, month, day, hour, 0, 0, DateTimeKind.Local));

    private static TransactionBuilder Spend(int cents, int month = 3, int day = 10) =>
        new TransactionBuilder().Cents(-cents).CreatedAt(Local(2024, month, day));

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

    private static Dictionary<string, CategoryResource> ById(params CategoryResource[] categories) =>
        categories.ToDictionary(c => c.Id);

    private const string Main = "main";
    private const string Saver = "saver";
    private const string OtherSaver = "other-saver";

    private static AccountResource Account(string id, string type, string ownership = AccountOwnershipTypes.Individual) => new()
    {
        Id = id,
        Type = "accounts",
        Attributes = new AccountAttributes { DisplayName = id, AccountType = type, OwnershipType = ownership },
    };

    private static List<AccountResource> Accounts(bool withHomeLoan = true) =>
    [
        Account(Main, AccountTypes.Transactional),
        Account(Saver, AccountTypes.Saver, AccountOwnershipTypes.Joint),
        Account(OtherSaver, AccountTypes.Saver, AccountOwnershipTypes.Joint),
        .. withHomeLoan ? [Account(HomeLoan, AccountTypes.HomeLoan, AccountOwnershipTypes.Joint)] : Array.Empty<AccountResource>(),
    ];

    private static SpendingInsights Calculate(
        IEnumerable<TransactionResource> transactions,
        Dictionary<string, CategoryResource>? categories = null,
        string categoryFilter = SpendingInsightsCalculator.AllValue,
        string tagFilter = SpendingInsightsCalculator.AllValue,
        DateTimeOffset? since = null,
        DateTimeOffset? until = null,
        string? homeLoanAccountId = HomeLoan,
        bool includeCurrentMonth = true,
        string accountId = Main)
    {
        var accounts = Accounts(withHomeLoan: homeLoanAccountId is not null);
        var spendable = SpendingInsightsCalculator.Spendable(transactions, accounts.Single(a => a.Id == accountId), accounts);
        return SpendingInsightsCalculator.Calculate(
            spendable, categories ?? [], categoryFilter, tagFilter, since ?? JanFirst, until, Now, includeCurrentMonth);
    }

    private static IReadOnlyList<decimal> Series(SpendingInsights insights, string bucketKey) =>
        insights.Series.Single(s => s.Bucket.Key == bucketKey).MonthlyTotals;

    [Fact]
    public void Buckets_AreInChartOrder()
    {
        Assert.Equal(
            ["good life", "personal", "home", "transport", "uncategorized"],
            SpendingInsightsCalculator.Buckets.Select(b => b.Key));
    }

    [Theory]
    [InlineData("Good life", "good life")]
    [InlineData("Personal", "personal")]
    [InlineData("Home", "home")]
    [InlineData("Transport", "transport")]
    [InlineData("  GOOD LIFE  ", "good life")]
    [InlineData("Investments", "uncategorized")]
    public void ClassifyBucket_MapsTopLevelCategoryName(string categoryName, string expected)
    {
        var categories = ById(Cat("c", categoryName));

        var bucket = SpendingInsightsCalculator.ClassifyBucket(Spend(100).Category("c").Build(), categories);

        Assert.Equal(expected, bucket);
    }

    [Fact]
    public void ClassifyBucket_WalksChildCategoryToTopLevelAncestor()
    {
        var categories = ById(Cat("home", "Home"), Cat("rent", "Rent", "home"), Cat("sub", "Sub", "rent"));

        Assert.Equal("home", SpendingInsightsCalculator.ClassifyBucket(Spend(100).Category("rent").Build(), categories));
        Assert.Equal("home", SpendingInsightsCalculator.ClassifyBucket(Spend(100).Category("sub").Build(), categories));
    }

    [Fact]
    public void ClassifyBucket_UsesTopmostKnownAncestor_WhenGrandparentMissing()
    {
        // "Transport" parent is absent from the payload, so the child itself is treated as the root.
        var categories = ById(Cat("fuel", "Transport", "missing-parent"));

        Assert.Equal("transport", SpendingInsightsCalculator.ClassifyBucket(Spend(100).Category("fuel").Build(), categories));
    }

    [Fact]
    public void ClassifyBucket_IsUncategorized_ForMissingBlankOrUnknownCategory()
    {
        var categories = ById(Cat("home", "Home"));

        Assert.Equal("uncategorized", SpendingInsightsCalculator.ClassifyBucket(Spend(100).Build(), categories));
        Assert.Equal("uncategorized", SpendingInsightsCalculator.ClassifyBucket(Spend(100).Category(" ").Build(), categories));
        Assert.Equal("uncategorized", SpendingInsightsCalculator.ClassifyBucket(Spend(100).Category("nope").Build(), categories));
    }

    [Fact]
    public void Calculate_TotalsPerBucketPerMonth_AndOverall()
    {
        var categories = ById(
            Cat("home", "Home"), Cat("rent", "Rent", "home"),
            Cat("fun", "Good life"),
            Cat("misc", "Other"));

        var insights = Calculate(
        [
            Spend(10_000, month: 2).Category("rent").Build(),
            Spend(2_550, month: 2).Category("fun").Build(),
            Spend(1_005, month: 2).Category("fun").Build(),
            Spend(4_000, month: 4).Category("rent").Build(),
            Spend(700, month: 4).Category("misc").Build(),
            Spend(300, month: 4).Build(),
        ],
        categories,
        since: Local(2024, 2, 1),
        until: Local(2024, 4, 30));

        Assert.Equal([new DateOnly(2024, 2, 1), new DateOnly(2024, 3, 1), new DateOnly(2024, 4, 1)], insights.Months);
        Assert.Equal([100m, 0m, 40m], Series(insights, "home"));
        Assert.Equal([35.55m, 0m, 0m], Series(insights, "good life"));
        Assert.Equal([0m, 0m, 10m], Series(insights, "uncategorized"));
        Assert.Equal([0m, 0m, 0m], Series(insights, "personal"));
        Assert.Equal([0m, 0m, 0m], Series(insights, "transport"));
        Assert.Equal(185.55m, insights.TotalSpent);
        Assert.Equal(61.85m, insights.MonthlyAverage);
        Assert.True(insights.HasAnySpending);
        Assert.Equal(6, insights.Transactions.Count);
    }

    [Fact]
    public void Calculate_Transactions_AreNewestFirst()
    {
        var insights = Calculate(
        [
            Spend(100, day: 1).Id("a").Build(),
            Spend(100, day: 20).Id("c").Build(),
            Spend(100, day: 10).Id("b").Build(),
        ]);

        Assert.Equal(["c", "b", "a"], insights.Transactions.Select(t => t.Id));
    }

    [Fact]
    public void Calculate_IgnoresPositiveAndZeroAmounts()
    {
        var insights = Calculate(
        [
            Spend(2_000).Build(),
            new TransactionBuilder().Cents(5_000).CreatedAt(Local(2024, 3, 11)).Description("Refund").Build(),
            new TransactionBuilder().Cents(0).CreatedAt(Local(2024, 3, 12)).Build(),
        ]);

        Assert.Single(insights.Transactions);
        Assert.Equal(20m, insights.TotalSpent);
    }

    [Fact]
    public void Calculate_EmptyInput_HasNoSpendingButStillHasMonths()
    {
        var insights = Calculate([], since: Local(2024, 5, 1));

        Assert.Empty(insights.Transactions);
        Assert.Equal([new DateOnly(2024, 5, 1), new DateOnly(2024, 6, 1)], insights.Months);
        Assert.Equal(0m, insights.TotalSpent);
        Assert.Equal(0m, insights.MonthlyAverage);
        Assert.False(insights.HasAnySpending);
        Assert.All(insights.Series, s => Assert.Equal([0m, 0m], s.MonthlyTotals));
    }

    [Fact]
    public void Calculate_MonthlyAverage_DividesByAllMonthsInRangeIncludingEmptyOnes()
    {
        var insights = Calculate([Spend(30_000, month: 1).Build()], since: Local(2024, 1, 1));

        Assert.Equal(6, insights.Months.Count);
        Assert.Equal(300m, insights.TotalSpent);
        Assert.Equal(50m, insights.MonthlyAverage);
    }

    [Fact]
    public void Calculate_ExcludesInternalAndHomeLoanTransactions()
    {
        var insights = Calculate(
        [
            Spend(1_000).Build(),
            Spend(2_000).Type(TransactionTypes.Transfer).Build(),
            Spend(3_000).Type(TransactionTypes.Interest).Build(),
            Spend(4_000).Account(HomeLoan).Build(),
            // Paying into the home loan from a spending account is real spend.
            Spend(5_000).TransferAccount(HomeLoan).Type(TransactionTypes.Transfer).Build(),
        ]);

        Assert.Equal(60m, insights.TotalSpent);
        Assert.Equal(2, insights.Transactions.Count);
    }

    [Fact]
    public void Calculate_AcrossYearBoundary_ListsEachMonthAndBucketsByLocalMonth()
    {
        var insights = Calculate(
        [
            new TransactionBuilder().Cents(-1_000).CreatedAt(Local(2023, 12, 31, hour: 23)).Build(),
            new TransactionBuilder().Cents(-2_000).CreatedAt(Local(2024, 1, 1, hour: 0)).Build(),
        ],
        since: Local(2023, 11, 20),
        until: Local(2024, 2, 10));

        Assert.Equal(
            [new DateOnly(2023, 11, 1), new DateOnly(2023, 12, 1), new DateOnly(2024, 1, 1), new DateOnly(2024, 2, 1)],
            insights.Months);
        Assert.Equal([0m, 10m, 20m, 0m], Series(insights, "uncategorized"));
    }

    [Fact]
    public void Calculate_SingleMonthRange_HasOneMonth()
    {
        var insights = Calculate([Spend(1_234, month: 3).Build()], since: Local(2024, 3, 5), until: Local(2024, 3, 25));

        Assert.Equal([new DateOnly(2024, 3, 1)], insights.Months);
        Assert.Equal(12.34m, insights.MonthlyAverage);
    }

    [Fact]
    public void Calculate_TransactionsOutsideMonthRange_AreListedButNotTotalled()
    {
        var insights = Calculate(
        [
            Spend(1_000, month: 3).Build(),
            Spend(9_000, month: 5).Build(),
        ],
        since: Local(2024, 3, 1),
        until: Local(2024, 3, 31));

        Assert.Equal(2, insights.Transactions.Count);
        Assert.Equal(10m, insights.TotalSpent);
    }

    [Fact]
    public void Calculate_NullSince_StartsAtEarliestFilteredTransactionMonth_AndNullUntilEndsAtNow()
    {
        var insights = SpendingInsightsCalculator.Calculate(
            [Spend(1_000, month: 4).Build(), Spend(1_000, month: 5).Build()],
            ById(), SpendingInsightsCalculator.AllValue, SpendingInsightsCalculator.AllValue, since: null, until: null, Now);

        Assert.Equal([new DateOnly(2024, 4, 1), new DateOnly(2024, 5, 1), new DateOnly(2024, 6, 1)], insights.Months);
    }

    [Fact]
    public void Calculate_NullSinceWithNoTransactions_FallsBackToCurrentMonth()
    {
        var insights = SpendingInsightsCalculator.Calculate(
            [], ById(), SpendingInsightsCalculator.AllValue, SpendingInsightsCalculator.AllValue, since: null, until: null, Now);

        Assert.Equal([new DateOnly(2024, 6, 1)], insights.Months);
        Assert.Equal(0m, insights.MonthlyAverage);
    }

    [Fact]
    public void Calculate_ExcludingCurrentMonth_DropsItFromTransactionsTotalsAndAverage()
    {
        var transactions = new[]
        {
            Spend(10_000, month: 3).Id("march").Build(),
            Spend(5_000, month: 6, day: 3).Id("june").Build(),
        };

        var included = Calculate(transactions);
        var excluded = Calculate(transactions, includeCurrentMonth: false);

        Assert.Equal(6, included.Months.Count);
        Assert.Equal(150m, included.TotalSpent);
        Assert.Equal(25m, included.MonthlyAverage);

        Assert.Equal(5, excluded.Months.Count);
        Assert.Equal(new DateOnly(2024, 5, 1), excluded.Months[^1]);
        Assert.Equal(["march"], excluded.Transactions.Select(t => t.Id));
        Assert.Equal(100m, excluded.TotalSpent);
        Assert.Equal(20m, excluded.MonthlyAverage);
    }

    [Fact]
    public void Calculate_ExcludingCurrentMonth_WhenWindowIsOnlyCurrentMonth_HasNoMonths()
    {
        var insights = Calculate([Spend(1_000, month: 6).Build()], since: Local(2024, 6, 1), includeCurrentMonth: false);

        Assert.Empty(insights.Months);
        Assert.Empty(insights.Transactions);
        Assert.Equal(0m, insights.MonthlyAverage);
        Assert.False(insights.HasAnySpending);
    }

    [Theory]
    [InlineData(2, 18, false)]
    [InlineData(2, 19, true)] // Leap-year February 2024 has 10 days left from the 19th.
    [InlineData(6, 19, false)]
    [InlineData(6, 20, true)]
    public void IncludeCurrentMonthByDefault_OnlyWithinNearMonthEndDays(int month, int day, bool expected)
    {
        Assert.Equal(expected, SpendingInsightsCalculator.IncludeCurrentMonthByDefault(Local(2024, month, day)));
    }

    [Fact]
    public void CategoryFilter_MatchesTransactionCategoryOrItsParentCategory()
    {
        var insights = Calculate(
        [
            Spend(1_000).Id("direct").Category("home").Build(),
            Spend(2_000).Id("child").Category("rent").ParentCategory("home").Build(),
            Spend(4_000).Id("other").Category("fun").Build(),
            Spend(8_000).Id("none").Build(),
        ],
        categoryFilter: "home");

        Assert.Equal(["child", "direct"], insights.Transactions.Select(t => t.Id).Order());
        Assert.Equal(30m, insights.TotalSpent);
    }

    [Fact]
    public void CategoryFilter_ChildCategory_DoesNotMatchSiblingsOrParentTransactions()
    {
        var insights = Calculate(
        [
            Spend(1_000).Id("rent").Category("rent").ParentCategory("home").Build(),
            Spend(2_000).Id("utilities").Category("utilities").ParentCategory("home").Build(),
            Spend(4_000).Id("home").Category("home").Build(),
        ],
        categoryFilter: "rent");

        Assert.Equal(["rent"], insights.Transactions.Select(t => t.Id));
    }

    [Fact]
    public void CategoryFilter_Uncategorized_KeepsOnlyTransactionsWithoutCategory()
    {
        var insights = Calculate(
        [
            Spend(1_000).Id("cat").Category("home").Build(),
            Spend(2_000).Id("none").Build(),
        ],
        categoryFilter: SpendingInsightsCalculator.UncategorizedValue);

        Assert.Equal(["none"], insights.Transactions.Select(t => t.Id));
    }

    [Fact]
    public void TagFilter_KeepsTransactionsWithThatTag()
    {
        var insights = Calculate(
        [
            Spend(1_000).Id("a").Tags("trip", "work").Build(),
            Spend(2_000).Id("b").Tags("work").Build(),
            Spend(4_000).Id("c").Build(),
        ],
        tagFilter: "trip");

        Assert.Equal(["a"], insights.Transactions.Select(t => t.Id));
        Assert.Equal(10m, insights.TotalSpent);
    }

    [Fact]
    public void TagFilter_Untagged_KeepsOnlyTransactionsWithNoTags()
    {
        var emptyTagList = Spend(3_000).Id("emptyList").Build();
        emptyTagList.Relationships!.Tags = new TransactionTagsRelationship { Data = [] };

        var insights = Calculate(
        [
            Spend(1_000).Id("tagged").Tags("trip").Build(),
            Spend(2_000).Id("untagged").Build(),
            emptyTagList,
        ],
        tagFilter: SpendingInsightsCalculator.UntaggedValue);

        Assert.Equal(["emptyList", "untagged"], insights.Transactions.Select(t => t.Id).Order());
    }

    [Fact]
    public void CategoryAndTagFilters_Combine()
    {
        var insights = Calculate(
        [
            Spend(1_000).Id("both").Category("home").Tags("trip").Build(),
            Spend(2_000).Id("catOnly").Category("home").Build(),
            Spend(4_000).Id("tagOnly").Category("fun").Tags("trip").Build(),
        ],
        categoryFilter: "home",
        tagFilter: "trip");

        Assert.Equal(["both"], insights.Transactions.Select(t => t.Id));
    }

    [Fact]
    public void Spendable_DropsInternalTransactions_SoTagIdsAreOnlyFromSpend()
    {
        var accounts = Accounts();
        var spendable = SpendingInsightsCalculator.Spendable(
        [
            Spend(100).Tags("b", "A").Build(),
            Spend(100).Type(TransactionTypes.Transfer).Tags("transfer-only").Build(),
            Spend(100).Tags("b").Build(),
        ],
        accounts[0],
        accounts);

        Assert.Equal(2, spendable.Count);
        Assert.Equal(["A", "b"], SpendingInsightsCalculator.TagIds(spendable));
    }

    [Fact]
    public void Spendable_ForSaver_CountsTransfersOutToTransactionalAsSpend()
    {
        var insights = Calculate(
        [
            Spend(1_000).Id("toMain").Type(TransactionTypes.Transfer).TransferAccount(Main).Build(),
            Spend(2_000).Id("cover").Type(TransactionTypes.Transfer).Build(),
            Spend(4_000).Id("scheduledToMain").Type(TransactionTypes.ScheduledTransfer).TransferAccount(Main).Build(),
            Spend(8_000).Id("toHomeLoan").Type(TransactionTypes.ScheduledTransfer).TransferAccount(HomeLoan).Build(),
        ],
        accountId: Saver);

        Assert.Equal(["cover", "scheduledToMain", "toHomeLoan", "toMain"], insights.Transactions.Select(t => t.Id).Order());
        Assert.Equal(150m, insights.TotalSpent);
    }

    [Fact]
    public void Spendable_ForSaver_IgnoresMovesBetweenSaversAndInterest()
    {
        var insights = Calculate(
        [
            Spend(1_000).Id("toOtherSaver").Type(TransactionTypes.Transfer).TransferAccount(OtherSaver).Build(),
            Spend(2_000).Id("interest").Type(TransactionTypes.Interest).Build(),
            Spend(4_000).Id("roundUp").Type(TransactionTypes.RoundUp).Build(),
            Spend(8_000).Id("toMain").Type(TransactionTypes.Transfer).TransferAccount(Main).Build(),
        ],
        accountId: Saver);

        Assert.Equal(["toMain"], insights.Transactions.Select(t => t.Id));
    }

    [Fact]
    public void SelectableAccounts_ExcludeHomeLoans_AndListTransactionalFirst()
    {
        var accounts = Accounts();
        accounts.Insert(0, Account("first-saver", AccountTypes.Saver));

        var selectable = SpendingInsightsCalculator.SelectableAccounts(accounts);

        Assert.Equal(["main", "first-saver", "saver", "other-saver"], selectable.Select(a => a.Id));
    }

    [Fact]
    public void TransactionalAccounts_ExcludesSaversAndHomeLoans()
    {
        var accounts = Accounts();
        accounts.Add(Account("2up", AccountTypes.Transactional, AccountOwnershipTypes.Joint));

        Assert.Equal(["main", "2up"], SpendingInsightsCalculator.TransactionalAccounts(accounts).Select(a => a.Id));
    }

    [Fact]
    public void DefaultSelection_IsAllTransactional_WhenThereAreSeveralTransactionalAccounts()
    {
        var accounts = Accounts();
        accounts.Add(Account("2up", AccountTypes.Transactional, AccountOwnershipTypes.Joint));

        var selection = SpendingInsightsCalculator.DefaultSelection(SpendingInsightsCalculator.SelectableAccounts(accounts));

        Assert.Equal(SpendingInsightsCalculator.AllTransactionalValue, selection);
    }

    [Fact]
    public void DefaultSelection_IsTheSoleTransactionalAccount_WhenThereIsOne()
    {
        var selection = SpendingInsightsCalculator.DefaultSelection(SpendingInsightsCalculator.SelectableAccounts(Accounts()));

        Assert.Equal(Main, selection);
    }

    [Fact]
    public void DefaultAccount_PrefersIndividualTransactional()
    {
        var selectable = SpendingInsightsCalculator.SelectableAccounts(
        [
            Account("saver", AccountTypes.Saver),
            Account("2up", AccountTypes.Transactional, AccountOwnershipTypes.Joint),
            Account("mine", AccountTypes.Transactional),
        ]);

        Assert.Equal("mine", SpendingInsightsCalculator.DefaultAccount(selectable)?.Id);
        Assert.Null(SpendingInsightsCalculator.DefaultAccount([]));
    }

    [Fact]
    public void OrderCategories_PutsParentsBeforeChildren_AndTreatsOrphansAsRoots()
    {
        var categories = new[]
        {
            Cat("rent", "Rent", "home"),
            Cat("fun", "Good life"),
            Cat("orphan", "Orphan", "missing"),
            Cat("home", "Home"),
            Cat("bars", "Bars", "fun"),
        };

        var ordered = SpendingInsightsCalculator.OrderCategories(categories);

        Assert.Equal(["fun", "bars", "orphan", "home", "rent"], ordered.Select(c => c.Id));
    }

    [Fact]
    public void OrderCategories_IncludesCyclicCategoriesExactlyOnce()
    {
        var categories = new[] { Cat("a", "A", "b"), Cat("b", "B", "a") };

        var ordered = SpendingInsightsCalculator.OrderCategories(categories);

        Assert.Equal(["a", "b"], ordered.Select(c => c.Id));
    }
}
