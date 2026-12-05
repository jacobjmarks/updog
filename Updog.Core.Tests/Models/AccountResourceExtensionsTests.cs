using Updog.Core.Models;

namespace Updog.Core.Tests.Models;

public sealed class AccountResourceExtensionsTests
{
    private static AccountResource Account(string id, string accountType) => new()
    {
        Id = id,
        Type = "accounts",
        Attributes = new AccountAttributes { AccountType = accountType },
    };

    [Fact]
    public void FindHomeLoanAccountId_NullSource_Throws()
    {
        IEnumerable<AccountResource> accounts = null!;

        Assert.Throws<ArgumentNullException>(() => accounts.FindHomeLoanAccountId());
    }

    [Fact]
    public void FindHomeLoanAccountId_NoAccounts_ReturnsNull()
    {
        Assert.Null(Array.Empty<AccountResource>().FindHomeLoanAccountId());
    }

    [Fact]
    public void FindHomeLoanAccountId_NoHomeLoan_ReturnsNull()
    {
        AccountResource[] accounts = [Account("a", AccountTypes.Transactional), Account("b", AccountTypes.Saver)];

        Assert.Null(accounts.FindHomeLoanAccountId());
    }

    [Fact]
    public void FindHomeLoanAccountId_OneHomeLoan_ReturnsItsId()
    {
        AccountResource[] accounts = [Account("a", AccountTypes.Transactional), Account("loan", AccountTypes.HomeLoan)];

        Assert.Equal("loan", accounts.FindHomeLoanAccountId());
    }

    [Fact]
    public void FindHomeLoanAccountId_MultipleHomeLoans_ReturnsFirst()
    {
        AccountResource[] accounts = [Account("loan-1", AccountTypes.HomeLoan), Account("loan-2", AccountTypes.HomeLoan)];

        Assert.Equal("loan-1", accounts.FindHomeLoanAccountId());
    }
}
