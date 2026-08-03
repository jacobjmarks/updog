using Updog.Core;
using Updog.Core.Models;

namespace Updog.WebApp.Services;

/// <summary>Wraps CachedUpBankDataSource and backfills from the live API when a request goes beyond cached coverage.</summary>
public sealed class FetchingDataSource(
    CachedUpBankDataSource cache,
    UpBankApiClient client,
    ResourceCacheService<TransactionResource> transactionCache,
    LocalStorageService localStorage) : IUpBankDataSource
{
    public const string CoverageFromStorageKey = "transactions-coverage-from";

    public CachedUpBankDataSource Cache => cache;

    public Task<IReadOnlyList<AccountResource>> GetAccountsAsync(CancellationToken ct = default) =>
        cache.GetAccountsAsync(ct);

    public async Task<IReadOnlyList<TransactionResource>> GetTransactionsAsync(
        DateTimeOffset? since = null,
        DateTimeOffset? until = null,
        string? accountId = null,
        CancellationToken ct = default)
    {
        if (since.HasValue && cache.TransactionCoverageFrom.HasValue && since.Value < cache.TransactionCoverageFrom.Value)
            await BackfillAsync(since.Value, ct);

        return await cache.GetTransactionsAsync(since, until, accountId, ct);
    }

    public Task<IReadOnlyList<CategoryResource>> GetCategoriesAsync(CancellationToken ct = default) =>
        cache.GetCategoriesAsync(ct);

    public Task<IReadOnlyList<TagResource>> GetTagsAsync(CancellationToken ct = default) =>
        cache.GetTagsAsync(ct);

    private async Task BackfillAsync(DateTimeOffset since, CancellationToken ct)
    {
        // Fetch only the uncovered gap: [since, current coverage boundary).
        var fetched = await client
            .GetAllTransactionsAsync(filterSince: since, filterUntil: cache.TransactionCoverageFrom!.Value, ct: ct)
            .ToListAsync(ct);
        ct.ThrowIfCancellationRequested();

        // Backfilled items are older than existing cache — append after, deduplicating the boundary.
        var existingIds = cache.Transactions.Select(t => t.Id).ToHashSet();
        var merged = cache.Transactions
            .Concat(fetched.Where(t => !existingIds.Contains(t.Id)))
            .ToList();

        await transactionCache.SaveAsync(merged, ct);
        await localStorage.SetItemAsync(CoverageFromStorageKey, since);
        cache.Transactions = merged;
        cache.TransactionCoverageFrom = since;
    }
}
