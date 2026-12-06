using Updog.Core.Models;

namespace Updog.Core.Tests.Models;

public sealed class AccountGroupingTests
{
    private static AccountResource Account(string id, string type, string ownership, int cents) => new()
    {
        Id = id,
        Attributes = new AccountAttributes
        {
            DisplayName = id,
            AccountType = type,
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
    public void Group_KeepsUnknownAccountTypesVisible()
    {
        var groups = AccountGrouping.Group([Account("x", "SOMETHING_NEW", AccountOwnershipTypes.Individual, 5)]);

        Assert.Equal(AccountKind.Other, Assert.Single(groups).Kind);
    }
}
