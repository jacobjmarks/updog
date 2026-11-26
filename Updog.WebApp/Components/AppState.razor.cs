using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Services;

namespace Updog.WebApp.Components;

public sealed partial class AppState : IDisposable
{
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private readonly TaskCompletionSource _ready = new();

    public bool IsReady { get; private set; } = false;
    // True after API key is validated; false until data is loaded so nav/pages stay locked.
    public bool IsAuthenticated { get; private set; } = false;
    public bool UserIsLoggedIn => IsAuthenticated && DataIsLoaded;
    public UpBankApiClient UpBankApiClient { get; private set; } = null!;
    public bool UserHasHomeLoanAccount { get; private set; } = false;

    private CachedUpBankDataSource _cachedSource = new();
    public IUpBankDataSource DataSource { get; private set; } = null!;
    public bool DataIsLoaded { get; private set; } = false;
    public string? DataLoadStatus { get; private set; }

    [Inject] private SessionStorageService SessionStorageService { get; set; } = null!;
    [Inject] private LocalStorageService LocalStorageService { get; set; } = null!;
    [Inject] private NavigationManager NavigationManager { get; set; } = null!;
    [Inject] private IEnumerable<IResourceCacheService> ResourceCaches { get; set; } = null!;
    [Inject] private ResourceCacheService<AccountResource> AccountCache { get; set; } = null!;
    [Inject] private ResourceCacheService<TransactionResource> TransactionCache { get; set; } = null!;
    [Inject] private ResourceCacheService<CategoryResource> CategoryCache { get; set; } = null!;
    [Inject] private ResourceCacheService<TagResource> TagCache { get; set; } = null!;

    private bool _initialisingFromCache;

    protected override async Task OnInitializedAsync()
    {
        var apiKey = await LocalStorageService.GetItemAsync<string>(StorageKeys.ApiKey)
            ?? await SessionStorageService.GetItemAsync<string>(StorageKeys.ApiKey);

        if (!string.IsNullOrEmpty(apiKey))
        {
            _initialisingFromCache = true;
            StateHasChanged();
            // Yield to the browser so the spinner renders before the synchronous decompression work begins.
            await Task.Delay(1);

            if (!await UpBankApiClient.PingAsync(apiKey))
                await LogoutAsync(); // stored key is invalid
            else
                await LoginInternalAsync(apiKey);

            _initialisingFromCache = false;
        }

        IsReady = true;
        _ready.TrySetResult();
    }

    public Task EnsureReadyAsync() => _ready.Task;

    public Task EnsureReadyAsync(CancellationToken ct) => _ready.Task.WaitAsync(ct);

    public async Task<bool> LoginAsync(string apiKey, bool rememberMe, CancellationToken ct = default)
    {
        if (!await UpBankApiClient.PingAsync(apiKey, ct))
            return false;

        if (rememberMe)
            await LocalStorageService.SetItemAsync(StorageKeys.ApiKey, apiKey);
        else
            await SessionStorageService.SetItemAsync(StorageKeys.ApiKey, apiKey);

        await LoginInternalAsync(apiKey, ct);
        return true;
    }

    public async Task LogoutAsync()
    {
        await LocalStorageService.RemoveItemAsync(StorageKeys.ApiKey);
        await SessionStorageService.RemoveItemAsync(StorageKeys.ApiKey);
        await Task.WhenAll(ResourceCaches.Select(c => c.ClearAsync()));

        IsAuthenticated = false;
        UpBankApiClient = null!;
        UserHasHomeLoanAccount = false;
        DataIsLoaded = false;
        await LocalStorageService.RemoveItemAsync(StorageKeys.TransactionsCoverageFrom);
        await LocalStorageService.RemoveItemAsync(StorageKeys.TransactionsCoverageByAccount);
        _cachedSource = new();
        DataSource = _cachedSource;
        StateHasChanged();

        NavigationManager.NavigateTo("login");
    }

    public async Task FullRefreshAsync(CancellationToken ct = default)
    {
        SetStatus("Fetching transactions…");
        var transactionSince = DateTimeOffset.UtcNow.AddMonths(-12);
        var transactions = await UpBankApiClient.GetAllTransactionsAsync(filterSince: transactionSince, ct: ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await TransactionCache.SaveAsync(transactions, ct);
        await LocalStorageService.        SetItemAsync(StorageKeys.TransactionsCoverageFrom, transactionSince);
                await LocalStorageService.RemoveItemAsync(StorageKeys.TransactionsCoverageByAccount);
        _cachedSource.Transactions = transactions;
        _cachedSource.TransactionCoverageFrom = transactionSince;

        SetStatus("Fetching accounts…");
        var accounts = await UpBankApiClient.GetAllAccountsAsync(ct: ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await AccountCache.SaveAsync(accounts, ct);
        _cachedSource.Accounts = accounts;

        SetStatus("Fetching categories…");
        var categories = (await UpBankApiClient.GetCategoriesAsync(ct: ct)).ToList();
        ct.ThrowIfCancellationRequested();
        await CategoryCache.SaveAsync(categories, ct);
        _cachedSource.Categories = categories;

        SetStatus("Fetching tags…");
        var tags = await UpBankApiClient.GetAllTagsAsync(ct: ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await TagCache.SaveAsync(tags, ct);
        _cachedSource.Tags = tags;

        _cachedSource.IsLoaded = true;
        DataIsLoaded = true;
        UserHasHomeLoanAccount = accounts.Any(a => a.Attributes.AccountType == AccountTypes.HomeLoan);
        SetStatus(null);
    }

    public async Task PartialRefreshAsync(CancellationToken ct = default)
    {
        if (_cachedSource.Transactions.Count == 0)
        {
            await FullRefreshAsync(ct);
            return;
        }

        SetStatus("Fetching recent transactions…");
        var existing = _cachedSource.Transactions;
        var existingIds = existing.Select(t => t.Id).ToHashSet();
        var oldestHeld = existing
            .Where(t => t.Attributes.Status == TransactionStatuses.Held)
            .MinBy(t => t.Attributes.CreatedAt);

        var fetched = new List<TransactionResource>();
        await foreach (var t in UpBankApiClient.GetAllTransactionsAsync(ct: ct).WithCancellation(ct))
        {
            fetched.Add(t);
            bool hitStableCache = existingIds.Contains(t.Id) && t.Attributes.Status == TransactionStatuses.Settled;
            bool pastOldestHeld = oldestHeld is not null && t.Attributes.CreatedAt <= oldestHeld.Attributes.CreatedAt;
            if (hitStableCache || pastOldestHeld)
                break;
        }

        var fetchedIds = fetched.Select(t => t.Id).ToHashSet();
        var merged = fetched.Concat(existing.Where(t => !fetchedIds.Contains(t.Id))).ToList();
        ct.ThrowIfCancellationRequested();
        await TransactionCache.SaveAsync(merged, ct);
        _cachedSource.Transactions = merged;

        SetStatus("Fetching accounts…");
        var accounts = await UpBankApiClient.GetAllAccountsAsync(ct: ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await AccountCache.SaveAsync(accounts, ct);
        _cachedSource.Accounts = accounts;

        SetStatus("Fetching categories…");
        var categories = (await UpBankApiClient.GetCategoriesAsync(ct: ct)).ToList();
        ct.ThrowIfCancellationRequested();
        await CategoryCache.SaveAsync(categories, ct);
        _cachedSource.Categories = categories;

        SetStatus("Fetching tags…");
        var tags = await UpBankApiClient.GetAllTagsAsync(ct: ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await TagCache.SaveAsync(tags, ct);
        _cachedSource.Tags = tags;

        UserHasHomeLoanAccount = accounts.Any(a => a.Attributes.AccountType == AccountTypes.HomeLoan);
        SetStatus(null);
    }

    private async Task<bool> TryLoadFromCacheAsync()
    {
        var accountsTask = AccountCache.TryGetCachedAsync();
        var transactionsTask = TransactionCache.TryGetCachedAsync();
        var categoriesTask = CategoryCache.TryGetCachedAsync();
        var tagsTask = TagCache.TryGetCachedAsync();
        await Task.WhenAll(accountsTask, transactionsTask, categoriesTask, tagsTask);

        var accounts = await accountsTask;
        var transactions = await transactionsTask;
        var categories = await categoriesTask;
        var tags = await tagsTask;

        if (accounts is null || transactions is null || categories is null || tags is null)
            return false;

        _cachedSource.Accounts = accounts;
        _cachedSource.Transactions = transactions;
        _cachedSource.Categories = categories;
        _cachedSource.Tags = tags;
        _cachedSource.TransactionCoverageFrom = await LocalStorageService.GetItemAsync<DateTimeOffset?>(StorageKeys.TransactionsCoverageFrom);
        _cachedSource.IsLoaded = true;
        DataIsLoaded = true;
        return true;
    }

    private void SetStatus(string? status)
    {
        DataLoadStatus = status;
        StateHasChanged();
    }

    private async Task LoginInternalAsync(string apiKey, CancellationToken ct = default)
    {
        IsAuthenticated = true;
        UpBankApiClient = new(apiKey);
        _cachedSource = new();
        DataSource = new FetchingDataSource(_cachedSource, UpBankApiClient, TransactionCache, LocalStorageService);

        await TryLoadFromCacheAsync();

        if (DataIsLoaded)
            UserHasHomeLoanAccount = _cachedSource.Accounts.Any(a => a.Attributes.AccountType == AccountTypes.HomeLoan);
        else
            UserHasHomeLoanAccount = (await UpBankApiClient.GetAccountsAsync(filterAccountType: AccountTypes.HomeLoan, ct: ct)).Data.Any();

        StateHasChanged();
    }

    public void Dispose()
    {
        UpBankApiClient?.Dispose();
    }
}
