namespace Updog.Core;

public static class AccountTypes
{
    public const string Transactional = "TRANSACTIONAL";
    public const string Saver = "SAVER";
    public const string HomeLoan = "HOME_LOAN";
}

/// <summary>Values of <c>accountSubtype</c> on saver accounts.</summary>
public static class SaverTypes
{
    public const string Saver = "SAVER";
    public const string MaybeBuy = "MAYBUY";
    public const string SaveUp1000 = "SAVE_UP_1000";
    public const string Essentials = "ESSENTIALS";
    public const string HomeDeposit = "HOME_DEPOSIT";
}

public static class AccountOwnershipTypes
{
    public const string Individual = "INDIVIDUAL";
    public const string Joint = "JOINT";
}

public static class TransactionStatuses
{
    public const string Held = "HELD";
    public const string Settled = "SETTLED";
}

public static class TransactionTypes
{
    public const string Purchase = "Purchase";
    public const string InternationalPurchase = "International Purchase";
    public const string EftposPurchase = "EFTPOS Purchase";
    public const string EftposWithdrawal = "EFTPOS Withdrawal";
    public const string EftposDeposit = "EFTPOS Deposit";
    public const string AtmCashOut = "ATM Cash Out";
    public const string InternationalAtmCashOut = "International ATM Cash Out";
    public const string AtmOperatorFee = "ATM Operator Fee";
    public const string DirectDebit = "Direct Debit";
    public const string DirectCredit = "Direct Credit";
    public const string Payment = "Payment";
    public const string PayAnyone = "Pay Anyone";
    public const string BpayPayment = "BPAY Payment";
    public const string OskoPaymentReceived = "Osko Payment Received";
    public const string Deposit = "Deposit";
    public const string BankAtPostDeposit = "Bank@Post Deposit";
    public const string Refund = "Refund";
    public const string Dividend = "Dividend";
    public const string BonusPayment = "Bonus Payment";
    public const string Salary = "Salary";
    public const string Interest = "Interest";
    public const string Transfer = "Transfer";
    public const string ScheduledTransfer = "Scheduled Transfer";
    public const string RoundUp = "Round Up";
    public const string Drawdown = "Drawdown";
    public const string LendersMortgageInsurance = "Lenders Mortgage Insurance";
    public const string Redraw = "Redraw";
}
