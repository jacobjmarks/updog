using MudBlazor;
using Updog.Core;
using Updog.Core.Models;

namespace Updog.WebApp.Components;

public static class TransactionIcons
{
    /// <summary>An icon for transactions that move money rather than buy from a merchant, or null for merchant
    /// payments (the avatar shows the merchant's initial instead). Unrecognised types fall back to the direction of
    /// the money.</summary>
    public static string? For(TransactionResource transaction) =>
        transaction.Attributes.TransactionType switch
        {
            null or TransactionTypes.Purchase or TransactionTypes.InternationalPurchase or TransactionTypes.EftposPurchase
                or TransactionTypes.DirectDebit or TransactionTypes.BpayPayment => null,
            TransactionTypes.RoundUp => Icons.Material.Filled.Savings,
            TransactionTypes.Transfer => Icons.Material.Filled.SwapHoriz,
            TransactionTypes.ScheduledTransfer => Icons.Material.Filled.Schedule,
            TransactionTypes.Salary => Icons.Material.Filled.Work,
            TransactionTypes.Interest => Icons.Material.Filled.Percent,
            TransactionTypes.Dividend => Icons.Material.Filled.TrendingUp,
            TransactionTypes.Refund => Icons.Material.Filled.Undo,
            TransactionTypes.PayAnyone or TransactionTypes.OskoPaymentReceived => Icons.Material.Filled.Person,
            TransactionTypes.Drawdown or TransactionTypes.Redraw => Icons.Material.Filled.ArrowDownward,
            TransactionTypes.LendersMortgageInsurance => Icons.Material.Filled.HealthAndSafety,
            TransactionTypes.AtmCashOut or TransactionTypes.InternationalAtmCashOut
                or TransactionTypes.AtmOperatorFee or TransactionTypes.BankAtPostDeposit => Icons.Material.Filled.LocalAtm,
            _ => transaction.Attributes.Amount.ValueInBaseUnits > 0
                ? Icons.Material.Filled.CallReceived
                : Icons.Material.Filled.CallMade,
        };
}
