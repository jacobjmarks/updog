namespace Updog.Core.Models;

public static class TransactionResourceExtensions
{
    public static bool IsInternal(this TransactionResource transaction)
    {
        return transaction.Attributes.TransactionType == "Transfer"
            || transaction.Attributes.TransactionType == "Interest";
    }
}
