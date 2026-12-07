using Updog.Core.Models;

namespace Updog.Core.Tests.Models;

public sealed class AccountGroupingTests
{
    private static AccountResource Account(string id, string type, string ownership, int cents, string? subtype = null) => new()
    {
        Id = id,
        Attributes = new AccountAttributes
        {
            DisplayName = id,
            AccountType = type,
            AccountSubtype = subtype,
            OwnershipType = ownership,
            Balance = new MoneyObject { CurrencyCode = "AUD", Value = (cents / 100m).ToString("0.00"), ValueInBaseUnits = cents },
        },
    };

    [Fact]
    public void Group_OrdersKindsSpendingSaversLoanAndPutsJointLast()
    {
        var groups = AccountGrouping.Group(
        [
            Account("loan", AccountTypes.HomeLoan, AccountOwnershipTypes.Individual, -50_000),
            Account("saver-2up", AccountTypes.Saver, AccountOwnershipTypes.Joint, 300),
            Account("saver", AccountTypes.Saver, AccountOwnershipTypes.Individual, 200),
            Account("spend-2up", AccountTypes.Transactional, AccountOwnershipTypes.Joint, 20),
            Account("spend", AccountTypes.Transactional, AccountOwnershipTypes.Individual, 10),
        ]);

        Assert.Equal([AccountKind.Spending, AccountKind.Saver, AccountKind.Loan], groups.Select(g => g.Kind));
        Assert.Equal(["spend", "spend-2up"], groups[0].Accounts.Select(a => a.Id));
        Assert.Equal(["saver", "saver-2up"], groups[1].Accounts.Select(a => a.Id));
    }

    [Fact]
    public void Group_SumsBalancesAndSkipsEmptyKinds()
    {
        var groups = AccountGrouping.Group(
        [
            Account("a", AccountTypes.Saver, AccountOwnershipTypes.Individual, 1_050),
            Account("b", AccountTypes.Saver, AccountOwnershipTypes.Individual, 250),
        ]);

        var group = Assert.Single(groups);
        Assert.Equal(1_300, group.TotalCents);
    }

    [Fact]
    public void Group_OrdersSaversOwnFirstThenByBalanceThenName()
    {
        var groups = AccountGrouping.Group(
        [
            Account("joint-big", AccountTypes.Saver, AccountOwnershipTypes.Joint, 9_000),
            Account("own-small", AccountTypes.Saver, AccountOwnershipTypes.Individual, 100),
            Account("own-b", AccountTypes.Saver, AccountOwnershipTypes.Individual, 500),
            Account("own-a", AccountTypes.Saver, AccountOwnershipTypes.Individual, 500),
        ]);

        Assert.Equal(["own-a", "own-b", "own-small", "joint-big"], groups[0].Accounts.Select(a => a.Id));
    }

    [Fact]
    public void Group_SaverOrderIgnoresLeadingEmojiInName()
    {
        var bills = Account("bills", AccountTypes.Saver, AccountOwnershipTypes.Individual, 100);
        bills.Attributes.DisplayName = "💵 Bills";
        var apples = Account("apples", AccountTypes.Saver, AccountOwnershipTypes.Individual, 100);
        apples.Attributes.DisplayName = "Apples";

        var groups = AccountGrouping.Group([bills, apples]);

        Assert.Equal(["apples", "bills"], groups[0].Accounts.Select(a => a.Id));
    }

    [Fact]
    public void Group_KeepsSpendingOrderAsGiven()
    {
        var groups = AccountGrouping.Group(
        [
            Account("spend-b", AccountTypes.Transactional, AccountOwnershipTypes.Individual, 1),
            Account("spend-a", AccountTypes.Transactional, AccountOwnershipTypes.Individual, 900),
        ]);

        Assert.Equal(["spend-b", "spend-a"], groups[0].Accounts.Select(a => a.Id));
    }

    [Fact]
    public void Group_KeepsUnknownAccountTypesVisible()
    {
        var groups = AccountGrouping.Group([Account("x", "SOMETHING_NEW", AccountOwnershipTypes.Individual, 5)]);

        Assert.Equal(AccountKind.Other, Assert.Single(groups).Kind);
    }

    [Fact]
    public void Group_SeparatesProductsAndOrdersThemSpendingEssentialsSaversMaybuysLoan()
    {
        var groups = AccountGrouping.Group(
        [
            Account("loan", AccountTypes.HomeLoan, AccountOwnershipTypes.Joint, -50_000),
            Account("maybuy", AccountTypes.Saver, AccountOwnershipTypes.Joint, 100, SaverTypes.MaybeBuy),
            Account("saver", AccountTypes.Saver, AccountOwnershipTypes.Joint, 200, SaverTypes.Saver),
            Account("essentials", AccountTypes.Saver, AccountOwnershipTypes.Joint, 300, SaverTypes.Essentials),
            Account("spend", AccountTypes.Transactional, AccountOwnershipTypes.Individual, 10),
        ]);

        Assert.Equal(
            [AccountKind.Spending, AccountKind.Essentials, AccountKind.Saver, AccountKind.Maybuy, AccountKind.Loan],
            groups.Select(g => g.Kind));
        Assert.All(groups, g => Assert.Single(g.Accounts));
    }

    [Fact]
    public void Group_ListsSaveUpLastAmongSaversAndKeepsHomeDepositAndMissingSubtypeAsSavers()
    {
        var groups = AccountGrouping.Group(
        [
            Account("save-up", AccountTypes.Saver, AccountOwnershipTypes.Individual, 9_000, SaverTypes.SaveUp1000),
            Account("home-deposit", AccountTypes.Saver, AccountOwnershipTypes.Individual, 100, SaverTypes.HomeDeposit),
            Account("legacy", AccountTypes.Saver, AccountOwnershipTypes.Individual, 200),
        ]);

        var group = Assert.Single(groups);
        Assert.Equal(AccountKind.Saver, group.Kind);
        Assert.Equal(["legacy", "home-deposit", "save-up"], group.Accounts.Select(a => a.Id));
    }
}
