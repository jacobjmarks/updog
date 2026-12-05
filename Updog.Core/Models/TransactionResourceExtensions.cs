namespace Updog.Core.Models;

public static class TransactionResourceExtensions
{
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

        if (type == "Interest")
            return true;

        if (type == "Transfer")
            return true;

        return false;
    }
}
