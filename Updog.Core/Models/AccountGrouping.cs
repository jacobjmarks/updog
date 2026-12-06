namespace Updog.Core.Models;

public enum AccountKind
{
    Spending,
    Saver,
    Loan,
    Other,
}

/// <summary>Accounts of one kind, with their summed balance in cents.</summary>
public sealed record AccountGroup(AccountKind Kind, string Title, IReadOnlyList<AccountResource> Accounts, long TotalCents);

/// <summary>Pure grouping of accounts for display.</summary>
public static class AccountGrouping
{
    public static AccountKind KindOf(this AccountResource account) => account.Attributes.AccountType switch
    {
        AccountTypes.Transactional => AccountKind.Spending,
        AccountTypes.Saver => AccountKind.Saver,
        AccountTypes.HomeLoan => AccountKind.Loan,
        _ => AccountKind.Other,
    };

    public static bool IsJoint(this AccountResource account) =>
        account.Attributes.OwnershipType == AccountOwnershipTypes.Joint;

    /// <summary>Groups by kind (spending, savers, loan, other), omitting empty groups. Within a group the account's own
    /// accounts come before joint (2Up) ones, otherwise the order given is kept.</summary>
    public static IReadOnlyList<AccountGroup> Group(IEnumerable<AccountResource> accounts)
    {
        var byKind = accounts.ToLookup(a => a.KindOf());

        return Enum.GetValues<AccountKind>()
            .Where(kind => byKind[kind].Any())
            .Select(kind =>
            {
                var items = byKind[kind].OrderBy(a => a.IsJoint()).ToList();
                return new AccountGroup(kind, TitleOf(kind), items, items.Sum(a => (long)a.Attributes.Balance.ValueInBaseUnits));
            })
            .ToList();
    }

    private static string TitleOf(AccountKind kind) => kind switch
    {
        AccountKind.Spending => "Spending",
        AccountKind.Saver => "Savers",
        AccountKind.Loan => "Home loan",
        _ => "Other",
    };
}
