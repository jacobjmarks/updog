namespace Updog.Core;

public static class AccountTypes
{
    public const string Transactional = "TRANSACTIONAL";
    public const string Saver = "SAVER";
    public const string HomeLoan = "HOME_LOAN";
}

public static class AccountOwnershipTypes
{
    public const string Individual = "INDIVIDUAL";
}

public static class TransactionStatuses
{
    public const string Held = "HELD";
    public const string Settled = "SETTLED";
}

public static class TransactionTypes
{
    public const string Salary = "Salary";
    public const string Interest = "Interest";
    public const string Transfer = "Transfer";
    public const string ScheduledTransfer = "Scheduled Transfer";
    public const string RoundUp = "Round Up";
}
