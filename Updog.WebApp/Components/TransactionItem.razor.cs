using Microsoft.AspNetCore.Components;
using Updog.Core.Models;

namespace Updog.WebApp.Components;

/// <summary>Renders one transaction in a <see cref="TransactionViewStyle"/>. Clicking the row reveals the
/// fields the row doesn't already show.</summary>
public sealed partial class TransactionItem
{
    private bool _expanded;

    [Parameter, EditorRequired] public TransactionResource Transaction { get; set; } = null!;
    [Parameter] public TransactionViewStyle Style { get; set; } = TransactionViewStyle.Default;
    [Parameter] public TransactionLookups Lookups { get; set; } = TransactionLookups.Empty;

    /// <summary>Show the date as well as the time (false under a day header, which already carries the date).</summary>
    [Parameter] public bool ShowDate { get; set; } = true;

    /// <summary>Show which account the transaction belongs to; useful when several accounts are mixed.</summary>
    [Parameter] public bool ShowAccount { get; set; }

    private bool Compact => Style == TransactionViewStyle.Compact;

    private void Toggle() => _expanded = !_expanded;

    /// <summary>The category, else (for things that could have one) "Uncategorized", else the transaction type.
    /// Categorized is true only for a real category, which is the only case worth emphasising.</summary>
    private (string Text, bool Categorized) Classification()
    {
        if (Lookups.Category(Transaction) is { } category)
            return (category.Attributes.Name, true);

        return Transaction.Attributes.IsCategorizable
            ? ("Uncategorized", false)
            : (Transaction.Attributes.TransactionType ?? "", false);
    }

    /// <summary>The account and, on joint accounts, who performed the transaction.</summary>
    private string? AccountText() => Join(
        ShowAccount ? Lookups.Account(Transaction)?.Attributes.DisplayName : null,
        Lookups.PerformedBy(Transaction));

    private static string? Join(params string?[] parts)
    {
        var text = string.Join(" · ", parts.Where(p => !string.IsNullOrEmpty(p)));
        return text.Length == 0 ? null : text;
    }

    /// <summary>Everything the row itself doesn't show.</summary>
    private List<(string Label, string Value)> DetailRows()
    {
        var a = Transaction.Attributes;
        var rows = new List<(string, string?)>
        {
            ("Statement text", Transaction.DistinctRawText()),
            ("Type", a.TransactionType),
            ("Transfer account", Lookups.TransferAccount(Transaction)?.Attributes.DisplayName),
            ("Card", CardText()),
            ("Settled", a.SettledAt is { } settled ? settled.LocalDateTime.ToString("d MMM yyyy, h:mm tt") : null),
            ("Account", Join(Lookups.Account(Transaction)?.Attributes.DisplayName, Lookups.PerformedBy(Transaction))),
            // The compact row leaves the round-up out.
            ("Round-up", Compact ? a.RoundUp?.Amount.ToDisplayString().TrimStart('-') : null),
        };

        return [.. rows.Where(r => !string.IsNullOrWhiteSpace(r.Item2)).Select(r => (r.Item1, r.Item2!))];
    }

    private string? CardText()
    {
        var card = Transaction.Attributes.CardPurchaseMethod;
        if (card is null || string.IsNullOrEmpty(card.Method))
            return null;

        // CARD_ON_FILE -> "Card on file"
        var method = card.Method.Replace('_', ' ').ToLowerInvariant();
        method = char.ToUpperInvariant(method[0]) + method[1..];
        return string.IsNullOrEmpty(card.CardNumberSuffix) ? method : $"{method} · •••• {card.CardNumberSuffix}";
    }
}
