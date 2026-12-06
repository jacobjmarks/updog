namespace Updog.Core.Models;

/// <summary>Pure helpers for presenting totals.</summary>
public static class MoneyDisplay
{
    /// <summary>A net figure with an explicit sign, matching item amounts where only money in is marked with "+".
    /// Zero is unsigned.</summary>
    public static string NetText(decimal amount)
    {
        if (amount == 0)
            return amount.ToString("C");

        return (amount < 0 ? "−" : "+") + Math.Abs(amount).ToString("C");
    }
}
