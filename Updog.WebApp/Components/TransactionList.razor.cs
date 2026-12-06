using Microsoft.AspNetCore.Components;
using Updog.Core.Models;

namespace Updog.WebApp.Components;

/// <summary>Renders transactions in the chosen <see cref="TransactionViewOptions"/>, optionally grouped by day and
/// revealed a page at a time.</summary>
public sealed partial class TransactionList
{
    private sealed record Section(DateOnly? Date, long TotalCents, List<TransactionResource> Items);

    private List<Section> _sections = [];
    private int _hidden;
    private int _visible;
    private IReadOnlyCollection<TransactionResource>? _source;

    [Parameter, EditorRequired] public IReadOnlyCollection<TransactionResource> Transactions { get; set; } = [];
    [Parameter] public TransactionViewOptions Options { get; set; } = new();
    [Parameter] public TransactionLookups Lookups { get; set; } = TransactionLookups.Empty;
    [Parameter] public bool ShowAccount { get; set; }
    [Parameter] public string EmptyText { get; set; } = "No transactions.";

    /// <summary>How many transactions to render before a "Show more" button; null renders everything.</summary>
    [Parameter] public int? PageSize { get; set; }

    protected override void OnParametersSet()
    {
        // A new list (e.g. different filters) starts again from the first page.
        if (!ReferenceEquals(_source, Transactions))
        {
            _source = Transactions;
            _visible = PageSize ?? int.MaxValue;
        }

        BuildSections();
    }

    private void ShowMore()
    {
        _visible = PageSize is { } size ? _visible + size : int.MaxValue;
        BuildSections();
    }

    private void BuildSections()
    {
        _sections = [];
        var remaining = _visible;

        IEnumerable<(DateOnly? Date, long Total, IReadOnlyList<TransactionResource> Items)> groups = Options.GroupByDay
            ? TransactionDisplay.GroupByDay(Transactions).Select(g => ((DateOnly?)g.Date, g.TotalCents, g.Transactions))
            : [(null, 0L, Transactions.ToList())];

        foreach (var (date, total, items) in groups)
        {
            if (remaining <= 0)
                break;

            var taken = items.Take(remaining).ToList();
            remaining -= taken.Count;
            _sections.Add(new Section(date, total, taken));
        }

        _hidden = Transactions.Count - _sections.Sum(s => s.Items.Count);
    }

    private string ListClass => string.Join(' ', new[]
    {
        "txn-list",
        Options.Style == TransactionViewStyle.Compact ? "txn-list-compact" : "txn-list-comfortable",
        ShowAccount ? "txn-has-account" : null,
        Options.GroupByDay ? null : "txn-has-date",
    }.Where(c => c is not null));

    private static string DayLabel(DateOnly date)
    {
        var today = DateOnly.FromDateTime(DateTime.Now);
        var formatted = date.ToString("ddd d MMM yyyy");
        if (date == today)
            return $"Today · {formatted}";
        return date == today.AddDays(-1) ? $"Yesterday · {formatted}" : formatted;
    }

    /// <summary>Net total with an explicit sign, matching the item amounts where only money in is marked.</summary>
    private static string FormatTotal(long cents) => (cents < 0 ? "−" : "+") + (Math.Abs(cents) / 100m).ToString("C");
}
