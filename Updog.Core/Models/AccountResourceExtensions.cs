namespace Updog.Core.Models;

public static class AccountResourceExtensions
{
    public static bool IsHomeLoan(this AccountResource account) =>
        account.Attributes.AccountType == AccountTypes.HomeLoan;

    /// <summary>Returns the first home-loan account, or null when there is none.</summary>
    public static AccountResource? FindHomeLoanAccount(this IEnumerable<AccountResource> accounts) =>
        accounts.FirstOrDefault(a => a.IsHomeLoan());

    public static string? FindHomeLoanAccountId(this IEnumerable<AccountResource> accounts) =>
        accounts.FindHomeLoanAccount()?.Id;
}
