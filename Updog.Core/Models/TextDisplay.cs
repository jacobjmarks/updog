namespace Updog.Core.Models;

/// <summary>Pure helpers for presenting text.</summary>
public static class TextDisplay
{
    /// <summary>"1 transaction", "3 transactions": the noun in the plural unless the count is exactly one.</summary>
    public static string Count(int count, string singular) => count == 1 ? $"1 {singular}" : $"{count} {singular}s";
}
