namespace Updog.Core;

public static class AccountTypes
{
    public const string Transactional = "TRANSACTIONAL";
    public const string Saver = "SAVER";
    public const string HomeLoan = "HOME_LOAN";
}

/// <summary>Values of <c>accountSubtype</c> on saver accounts and <c>saverType</c> on <c>SaverResource</c>.</summary>
public static class SaverTypes
{
    public const string Saver = "SAVER";
    public const string MaybeBuy = "MAYBUY";
    public const string SaveUp1000 = "SAVE_UP_1000";
    public const string Essentials = "ESSENTIALS";
    public const string HomeDeposit = "HOME_DEPOSIT";
}

/// <summary><c>MaybuyInfoObject.status</c>.</summary>
public static class MaybuyStatuses
{
    public const string Active = "ACTIVE";
    public const string Paused = "PAUSED";
    public const string Saved = "SAVED";
    public const string Bought = "BOUGHT";
    public const string NotBought = "NOT_BOUGHT";
    public const string Deleted = "DELETED";
}

/// <summary><c>MaybuyInfoObject.installmentFrequency</c>.</summary>
public static class InstallmentFrequencies
{
    public const string Daily = "DAILY";
    public const string Weekly = "WEEKLY";
    public const string Fortnightly = "FORTNIGHTLY";
    public const string Monthly = "MONTHLY";
}

/// <summary><c>EssentialsInfoObject.state</c>.</summary>
public static class EssentialsSaverStates
{
    public const string Activating = "ACTIVATING";
    public const string Active = "ACTIVE";
    public const string PendingClosure = "PENDING_CLOSURE";
}

/// <summary><c>EssentialsInfoObject.automatedSavingsMethod</c>.</summary>
public static class AutomatedSavingsMethods
{
    public const string None = "NONE";
    public const string ManualAutoTransfer = "MANUAL_AUTO_TRANSFER";
    public const string DynamicAutoTransfer = "DYNAMIC_AUTO_TRANSFER";
}

/// <summary>Values of the <c>filter[accountStatus]</c> query parameter.</summary>
public static class AccountStatuses
{
    /// <summary>Every lifecycle of a saver account (the API default).</summary>
    public const string All = "ALL";
    /// <summary>Only the saver's current lifecycle.</summary>
    public const string Current = "CURRENT";
}

/// <summary>Values of <c>page[size]</c>.</summary>
public static class PageSizes
{
    /// <summary>Used when a caller doesn't ask for a size. Small, so incremental refreshes stop early.</summary>
    public const int Default = 100;

    /// <summary>Largest size the API accepts (1001 is a 400).</summary>
    public const int Max = 1000;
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
