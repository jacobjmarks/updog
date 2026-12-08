using Updog.Core;
using Updog.Core.Models;

namespace Updog.WebApp.Services;

/// <summary>
/// Loads and refreshes accounts/savers/transactions/categories/tags into a <see cref="CachedUpBankDataSource"/>
/// and persists them to the resource caches. Reports one progress message per step via <paramref name="reportStatus"/>;
/// the caller clears the status once it has finished updating its own state.
/// </summary>
public sealed class DataSyncService(
    UpBankApiClient client,
    CachedUpBankDataSource cache,
    ResourceCacheService<TransactionResource> transactionCache,
    ResourceCacheService<AccountResource> accountCache,
    ResourceCacheService<SaverResource> saverCache,
    ResourceCacheService<CategoryResource> categoryCache,
    ResourceCacheService<TagResource> tagCache,
    LocalStorageService localStorage,
    Action<string?> reportStatus)
{
    /// <summary>Populates the cache from local storage; returns false (leaving it untouched) if any resource is missing.</summary>
    public async Task<bool> TryLoadFromCacheAsync()
    {
        var cacheAccountStatus = await localStorage.GetItemAsync<string>(StorageKeys.CacheAccountStatus);
        if (cacheAccountStatus != AccountStatuses.Current)
            return false;

        var accountsTask = accountCache.TryGetCachedAsync();
        var saversTask = saverCache.TryGetCachedAsync();
        var transactionsTask = transactionCache.TryGetCachedAsync();
        var categoriesTask = categoryCache.TryGetCachedAsync();
        var tagsTask = tagCache.TryGetCachedAsync();
        await Task.WhenAll(accountsTask, saversTask, transactionsTask, categoriesTask, tagsTask);

        var accounts = await accountsTask;
        var savers = await saversTask;
        var transactions = await transactionsTask;
        var categories = await categoriesTask;
        var tags = await tagsTask;

        if (accounts is null || savers is null || transactions is null || categories is null || tags is null)
            return false;

        cache.Accounts = accounts;
        cache.Savers = savers;
        cache.Transactions = transactions;
        cache.Categories = categories;
        cache.Tags = tags;
        cache.TransactionCoverageFrom = await localStorage.GetItemAsync<DateTimeOffset?>(StorageKeys.TransactionsCoverageFrom);
        cache.IsLoaded = true;
        return true;
    }

    public async Task FullRefreshAsync(CancellationToken ct = default)
    {
        reportStatus("Fetching transactions…");
        var transactionSince = DateTimeOffset.UtcNow.AddMonths(-12);
        var transactions = await client.GetAllTransactionsAsync(pageSize: PageSizes.Max, filterSince: transactionSince, filterAccountStatus: AccountStatuses.Current, ct: ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await transactionCache.SaveAsync(transactions, ct);
        await localStorage.SetItemAsync(StorageKeys.TransactionsCoverageFrom, transactionSince);
        await localStorage.RemoveItemAsync(StorageKeys.TransactionsCoverageByAccount);
        cache.Transactions = transactions;
        cache.TransactionCoverageFrom = transactionSince;

        await RefreshAccountsSaversCategoriesAndTagsAsync(ct);
        await localStorage.SetItemAsync(StorageKeys.CacheAccountStatus, AccountStatuses.Current);

        cache.IsLoaded = true;
    }

    /// <summary>Fetches only new/changed transactions (see <see cref="TransactionMerge"/>); falls back to a full refresh when nothing is cached.</summary>
    public async Task PartialRefreshAsync(CancellationToken ct = default)
    {
        if (cache.Transactions.Count == 0)
        {
            await FullRefreshAsync(ct);
            return;
        }

        reportStatus("Fetching recent transactions…");
        var existing = cache.Transactions;
        var existingIds = existing.Select(t => t.Id).ToHashSet();
        var oldestHeld = TransactionMerge.OldestHeldCreatedAt(existing);

        var fetched = new List<TransactionResource>();
        await foreach (var t in client.GetAllTransactionsAsync(filterAccountStatus: AccountStatuses.Current, ct: ct).WithCancellation(ct))
        {
            fetched.Add(t);
            if (TransactionMerge.ShouldStopPaging(t, existingIds, oldestHeld))
                break;
        }

        var merged = TransactionMerge.MergeRefreshed(fetched, existing);
        ct.ThrowIfCancellationRequested();
        await transactionCache.SaveAsync(merged, ct);
        cache.Transactions = merged;

        await RefreshAccountsSaversCategoriesAndTagsAsync(ct);
    }

    private async Task RefreshAccountsSaversCategoriesAndTagsAsync(CancellationToken ct)
    {
        reportStatus("Fetching accounts…");
        var accounts = await client.GetAllAccountsAsync(pageSize: PageSizes.Max, filterAccountStatus: AccountStatuses.Current, ct: ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await accountCache.SaveAsync(accounts, ct);
        cache.Accounts = accounts;

        reportStatus("Fetching savers…");
        var savers = await client.GetAllSaversAsync(pageSize: PageSizes.Max, ct: ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await saverCache.SaveAsync(savers, ct);
        cache.Savers = savers;

        reportStatus("Fetching categories…");
        var categories = (await client.GetCategoriesAsync(ct: ct)).ToList();
        ct.ThrowIfCancellationRequested();
        await categoryCache.SaveAsync(categories, ct);
        cache.Categories = categories;

        reportStatus("Fetching tags…");
        var tags = await client.GetAllTagsAsync(pageSize: PageSizes.Max, ct: ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await tagCache.SaveAsync(tags, ct);
        cache.Tags = tags;
    }
}
