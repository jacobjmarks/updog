namespace Updog.Core.Models;

public static class TransactionResourceExtensions
{
    /// <summary>Total effect on the account balance, in cents: the amount plus any round-up, which Up deducts with
    /// the purchase without listing a separate transaction.</summary>
    public static long BalanceChangeCents(this TransactionResource transaction) =>
        transaction.Attributes.Amount.ValueInBaseUnits + (transaction.Attributes.RoundUp?.Amount.ValueInBaseUnits ?? 0);

    public static bool IsInternal(this TransactionResource transaction, string? homeLoanAccountId)
    {
        var type = transaction.Attributes.TransactionType;
        var accountId = transaction.Relationships?.Account?.Data?.Id;
        var transferAccountId = transaction.Relationships?.TransferAccount?.Data?.Id;

        // Without a home loan there is nothing to compare against: a null transfer account must not match.
        if (homeLoanAccountId is not null)
        {
            if (transferAccountId == homeLoanAccountId)
                return false;

            if (accountId == homeLoanAccountId)
                return true;
        }

        // Moves between the user's own accounts and savers (including closed savers, which have no transfer
        // account). Scheduled transfers and round-ups only ever target savers/goals in real data; a scheduled
        // transfer into the home loan was already handled above as an external outflow.
        return type is TransactionTypes.Interest
            or TransactionTypes.Transfer
            or TransactionTypes.ScheduledTransfer
            or TransactionTypes.RoundUp;
    }
}
