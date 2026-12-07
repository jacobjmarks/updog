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

    /// <summary>Savers: the account's own before joint (2Up), then largest balance first, then by name. The API has no
    /// custom order and does not say which savers the user has hidden, so this is a display choice.</summary>
    public static readonly IComparer<AccountResource> SaverOrder = Comparer<AccountResource>.Create((x, y) =>
    {
        var byOwnership = x.IsJoint().CompareTo(y.IsJoint());
        if (byOwnership != 0)
            return byOwnership;

        var byBalance = y.Attributes.Balance.ValueInBaseUnits.CompareTo(x.Attributes.Balance.ValueInBaseUnits);
        if (byBalance != 0)
            return byBalance;

        return StringComparer.OrdinalIgnoreCase.Compare(PlainName(x), PlainName(y));
    });

    /// <summary>Groups by kind (spending, savers, loan, other), omitting empty groups. Within a group the account's own
    /// accounts come before joint (2Up) ones, otherwise the order given is kept. Savers use <see cref="SaverOrder"/>.</summary>
    public static IReadOnlyList<AccountGroup> Group(IEnumerable<AccountResource> accounts)
    {
        var byKind = accounts.ToLookup(a => a.KindOf());

        return Enum.GetValues<AccountKind>()
            .Where(kind => byKind[kind].Any())
            .Select(kind =>
            {
                var items = kind == AccountKind.Saver
                    ? byKind[kind].Order(SaverOrder).ToList()
                    : byKind[kind].OrderBy(a => a.IsJoint()).ToList();
                return new AccountGroup(kind, TitleOf(kind), items, items.Sum(a => a.Attributes.Balance.ValueInBaseUnits));
            })
            .ToList();
    }

    private static string PlainName(AccountResource account) =>
        TextDisplay.SplitLeadingEmoji(account.Attributes.DisplayName).Text;

    private static string TitleOf(AccountKind kind) => kind switch
    {
        AccountKind.Spending => "Spending",
        AccountKind.Saver => "Savers",
        AccountKind.Loan => "Home loan",
        _ => "Other",
    };
}
