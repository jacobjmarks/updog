using Updog.Core;
using Updog.Core.Insights;
using Updog.Core.Models;

namespace Updog.WebApp.Components;

/// <summary>Category and account lookups needed to render a transaction beyond its own attributes.</summary>
public sealed class TransactionLookups
{
    private readonly IReadOnlyDictionary<string, CategoryResource> _categories;
    private readonly IReadOnlyDictionary<string, AccountResource> _accounts;

    public TransactionLookups(
        IReadOnlyDictionary<string, CategoryResource>? categories = null,
        IEnumerable<AccountResource>? accounts = null)
    {
        _categories = categories ?? new Dictionary<string, CategoryResource>();
        _accounts = (accounts ?? []).ToDictionary(a => a.Id, StringComparer.Ordinal);
    }

    public static TransactionLookups Empty { get; } = new();

    public CategoryResource? Category(TransactionResource transaction) =>
        Find(_categories, transaction.Relationships?.Category?.Data?.Id);

    public CategoryResource? ParentCategory(TransactionResource transaction) =>
        Find(_categories, transaction.Relationships?.ParentCategory?.Data?.Id);

    /// <summary>The colour of the spending bucket the category rolls up to; null when uncategorised.</summary>
    public string? CategoryColor(TransactionResource transaction)
    {
        var key = SpendingInsightsCalculator.ClassifyBucket(transaction, _categories);
        return key == SpendingInsightsCalculator.UncategorizedBucket
            ? null
            : SpendingInsightsCalculator.Buckets.First(b => b.Key == key).ColorHex;
    }

    public AccountResource? Account(string? id) => Find(_accounts, id);

    public AccountResource? Account(TransactionResource transaction) => Account(transaction.Relationships?.Account?.Data?.Id);

    public AccountResource? TransferAccount(TransactionResource transaction) =>
        Account(transaction.Relationships?.TransferAccount?.Data?.Id);

    /// <summary>The performing customer is only informative on joint accounts, where either person can act.</summary>
    public string? PerformedBy(TransactionResource transaction) =>
        Account(transaction)?.Attributes.OwnershipType == AccountOwnershipTypes.Joint
            ? transaction.Attributes.PerformingCustomer?.DisplayName
            : null;

    private static T? Find<T>(IReadOnlyDictionary<string, T> items, string? id) where T : class =>
        id is not null && items.TryGetValue(id, out var item) ? item : null;
}
