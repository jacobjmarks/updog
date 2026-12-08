using Updog.Core;
using Updog.Core.Models;

namespace Updog.WebApp.Services;

public sealed class CachedUpBankDataSource : IUpBankDataSource
{
    public IReadOnlyList<AccountResource> Accounts { get; internal set; } = [];
    public IReadOnlyList<SaverResource> Savers { get; internal set; } = [];
    public IReadOnlyList<TransactionResource> Transactions { get; internal set; } = [];
    public IReadOnlyList<CategoryResource> Categories { get; internal set; } = [];
    public IReadOnlyList<TagResource> Tags { get; internal set; } = [];
    public bool IsLoaded { get; internal set; }
    /// <summary>Oldest date covered by the in-memory transaction data; null means all-time coverage or not loaded.</summary>
    public DateTimeOffset? TransactionCoverageFrom { get; internal set; }

    public Task<IReadOnlyList<AccountResource>> GetAccountsAsync(CancellationToken ct = default) =>
        Task.FromResult(Accounts);

    public Task<IReadOnlyList<SaverResource>> GetSaversAsync(CancellationToken ct = default) =>
        Task.FromResult(Savers);

    public Task<IReadOnlyList<TransactionResource>> GetTransactionsAsync(
        DateTimeOffset? since = null,
        DateTimeOffset? until = null,
        string? accountId = null,
        CancellationToken ct = default)
    {
        IEnumerable<TransactionResource> result = Transactions;

        if (accountId is not null)
            result = result.Where(t => t.Relationships?.Account?.Data?.Id == accountId);
        if (since.HasValue)
            result = result.Where(t => t.Attributes.CreatedAt >= since.Value);
        if (until.HasValue)
            result = result.Where(t => t.Attributes.CreatedAt <= until.Value);

        return Task.FromResult<IReadOnlyList<TransactionResource>>(result.ToList());
    }

    public Task<IReadOnlyList<CategoryResource>> GetCategoriesAsync(CancellationToken ct = default) =>
        Task.FromResult(Categories);

    public Task<IReadOnlyList<TagResource>> GetTagsAsync(CancellationToken ct = default) =>
        Task.FromResult(Tags);
}
