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
    public const string CoverageByAccountStorageKey = "transactions-coverage-by-account";

    private Dictionary<string, DateTimeOffset>? _coverageByAccount;

    public CachedUpBankDataSource Cache => cache;

    public Task<IReadOnlyList<AccountResource>> GetAccountsAsync(CancellationToken ct = default) =>
        cache.GetAccountsAsync(ct);

    public async Task<IReadOnlyList<TransactionResource>> GetTransactionsAsync(
        DateTimeOffset? since = null,
        DateTimeOffset? until = null,
        string? accountId = null,
        CancellationToken ct = default)
    {
        // Unbounded requests should still backfill beyond preload coverage when needed.
        var resolvedSince = since ?? DateTimeOffset.MinValue;
        var resolvedUntil = until ?? DateTimeOffset.MaxValue;

        if (accountId is not null)
        {
            var accountCoverageFrom = await GetCoverageByAccountAsync(accountId)
                ?? cache.TransactionCoverageFrom;
            if (accountCoverageFrom.HasValue && resolvedSince < accountCoverageFrom.Value)
                await BackfillByAccountAsync(accountId, resolvedSince, accountCoverageFrom.Value, ct);
        }
        else
        {
            if (cache.TransactionCoverageFrom.HasValue && resolvedSince < cache.TransactionCoverageFrom.Value)
                await BackfillAsync(resolvedSince, cache.TransactionCoverageFrom.Value, ct);
        }

        return await cache.GetTransactionsAsync(resolvedSince, resolvedUntil, accountId, ct);
    }

    public Task<IReadOnlyList<CategoryResource>> GetCategoriesAsync(CancellationToken ct = default) =>
        cache.GetCategoriesAsync(ct);

    public Task<IReadOnlyList<TagResource>> GetTagsAsync(CancellationToken ct = default) =>
        cache.GetTagsAsync(ct);

    public async Task MergeAndPersistTransactionsAsync(
        IEnumerable<TransactionResource> fetched,
        string? accountId,
        CancellationToken ct)
    {
        var fetchedList = fetched.ToList();
        if (fetchedList.Count == 0)
            return;

        var merged = MergeWithCache(fetchedList);
        await transactionCache.SaveAsync(merged, ct);
        cache.Transactions = merged;

        var oldestFetched = fetchedList.Min(t => t.Attributes.CreatedAt);
        if (accountId is null)
        {
            if (!cache.TransactionCoverageFrom.HasValue || oldestFetched < cache.TransactionCoverageFrom.Value)
            {
                cache.TransactionCoverageFrom = oldestFetched;
                await localStorage.SetItemAsync(CoverageFromStorageKey, oldestFetched);
            }
            return;
        }

        await SetCoverageByAccountAsync(accountId, oldestFetched);
    }

    private async Task BackfillAsync(DateTimeOffset since, DateTimeOffset untilExclusive, CancellationToken ct)
    {
        // Fetch only the uncovered gap: [since, current coverage boundary).
        var fetched = await client
            .GetAllTransactionsAsync(filterSince: since, filterUntil: untilExclusive, ct: ct)
            .ToListAsync(ct);
        ct.ThrowIfCancellationRequested();

        var merged = MergeWithCache(fetched);

        await transactionCache.SaveAsync(merged, ct);
        await localStorage.SetItemAsync(CoverageFromStorageKey, since);
        cache.Transactions = merged;
        cache.TransactionCoverageFrom = since;
    }

    private async Task BackfillByAccountAsync(
        string accountId,
        DateTimeOffset since,
        DateTimeOffset untilExclusive,
        CancellationToken ct)
    {
        // For account-scoped pages we only backfill that account's gap, then merge into shared cache.
        var fetched = await client
            .GetAllTransactionsByAccountAsync(accountId, filterSince: since, filterUntil: untilExclusive, ct: ct)
            .ToListAsync(ct);
        ct.ThrowIfCancellationRequested();

        var merged = MergeWithCache(fetched);
        await transactionCache.SaveAsync(merged, ct);
        cache.Transactions = merged;

        await SetCoverageByAccountAsync(accountId, since);
    }

    private List<TransactionResource> MergeWithCache(IEnumerable<TransactionResource> fetched)
    {
        // Backfilled items are older than existing cache — append after, deduplicating the boundary.
        var existingIds = cache.Transactions.Select(t => t.Id).ToHashSet();
        return cache.Transactions
            .Concat(fetched.Where(t => !existingIds.Contains(t.Id)))
            .ToList();
    }

    private async Task<DateTimeOffset?> GetCoverageByAccountAsync(string accountId)
    {
        if (_coverageByAccount is null)
        {
            _coverageByAccount = await localStorage.GetItemAsync<Dictionary<string, DateTimeOffset>>(CoverageByAccountStorageKey)
                ?? [];
        }

        return _coverageByAccount.TryGetValue(accountId, out var value) ? value : null;
    }

    private async Task SetCoverageByAccountAsync(string accountId, DateTimeOffset since)
    {
        if (_coverageByAccount is null)
            _coverageByAccount = [];

        _coverageByAccount[accountId] = since;
        await localStorage.SetItemAsync(CoverageByAccountStorageKey, _coverageByAccount);
    }
}
