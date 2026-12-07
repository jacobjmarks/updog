namespace Updog.Core.Models;

/// <summary>The kinds of account, in the order the Accounts page lists them.</summary>
public enum AccountKind
{
    Spending,
    Essentials,
    Saver,
    Maybuy,
    Loan,
    Other,
}

/// <summary>Accounts of one kind, with their summed balance in cents.</summary>
public sealed record AccountGroup(AccountKind Kind, string Title, IReadOnlyList<AccountResource> Accounts, long TotalCents);

/// <summary>Pure grouping of accounts for display.</summary>
public static class AccountGrouping
{
    /// <summary>Essentials and Maybuy are savers by <c>accountType</c>; <c>accountSubtype</c> tells them apart. Every
    /// other saver product (Saver, Save Up 1000, Home Deposit) is a plain <see cref="AccountKind.Saver"/>.</summary>
    public static AccountKind KindOf(this AccountResource account) => account.Attributes.AccountType switch
    {
        AccountTypes.Transactional => AccountKind.Spending,
        AccountTypes.Saver => account.Attributes.AccountSubtype switch
        {
            SaverTypes.Essentials => AccountKind.Essentials,
            SaverTypes.MaybeBuy => AccountKind.Maybuy,
            _ => AccountKind.Saver,
        },
        AccountTypes.HomeLoan => AccountKind.Loan,
        _ => AccountKind.Other,
    };

    public static bool IsJoint(this AccountResource account) =>
        account.Attributes.OwnershipType == AccountOwnershipTypes.Joint;

    /// <summary>Savers: Save Up 1000 last, then the account's own before joint (2Up), then largest balance first, then by
    /// name. The API has no custom order and does not say which savers the user has hidden, so this is a display
    /// choice.</summary>
    public static readonly IComparer<AccountResource> SaverOrder = Comparer<AccountResource>.Create((x, y) =>
    {
        var bySaveUp = IsSaveUp(x).CompareTo(IsSaveUp(y));
        if (bySaveUp != 0)
            return bySaveUp;

        var byOwnership = x.IsJoint().CompareTo(y.IsJoint());
        if (byOwnership != 0)
            return byOwnership;

        var byBalance = y.Attributes.Balance.ValueInBaseUnits.CompareTo(x.Attributes.Balance.ValueInBaseUnits);
        if (byBalance != 0)
            return byBalance;

        return StringComparer.OrdinalIgnoreCase.Compare(PlainName(x), PlainName(y));
    });

    /// <summary>Groups by kind in <see cref="AccountKind"/> order, omitting empty groups. Within a group the account's own
    /// accounts come before joint (2Up) ones, otherwise the order given is kept. Essentials, savers and Maybuys use
    /// <see cref="SaverOrder"/>.</summary>
    public static IReadOnlyList<AccountGroup> Group(IEnumerable<AccountResource> accounts)
    {
        var byKind = accounts.ToLookup(a => a.KindOf());

        return Enum.GetValues<AccountKind>()
            .Where(kind => byKind[kind].Any())
            .Select(kind =>
            {
                var items = kind is AccountKind.Essentials or AccountKind.Saver or AccountKind.Maybuy
                    ? byKind[kind].Order(SaverOrder).ToList()
                    : byKind[kind].OrderBy(a => a.IsJoint()).ToList();
                return new AccountGroup(kind, TitleOf(kind), items, items.Sum(a => a.Attributes.Balance.ValueInBaseUnits));
            })
            .ToList();
    }

    private static bool IsSaveUp(AccountResource account) => account.Attributes.AccountSubtype == SaverTypes.SaveUp1000;

    private static string PlainName(AccountResource account) =>
        TextDisplay.SplitLeadingEmoji(account.Attributes.DisplayName).Text;

    private static string TitleOf(AccountKind kind) => kind switch
    {
        AccountKind.Spending => "Spending",
        AccountKind.Essentials => "Essentials",
        AccountKind.Saver => "Savers",
        AccountKind.Maybuy => "Maybuys",
        AccountKind.Loan => "Home loan",
        _ => "Other",
    };
}
