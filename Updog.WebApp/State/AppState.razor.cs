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
    public string? HomeLoanAccountId { get; private set; }
    public bool UserHasHomeLoanAccount => HomeLoanAccountId is not null;

    private CachedUpBankDataSource _cachedSource = new();
    public IUpBankDataSource DataSource { get; private set; } = null!;
    public bool DataIsLoaded { get; private set; } = false;
    public string? DataLoadStatus { get; private set; }

    [Inject] private SessionStorageService SessionStorageService { get; set; } = null!;
    [Inject] private LocalStorageService LocalStorageService { get; set; } = null!;
    [Inject] private NavigationManager NavigationManager { get; set; } = null!;
    [Inject] private IEnumerable<IResourceCacheService> ResourceCaches { get; set; } = null!;
    [Inject] private ResourceCacheService<AccountResource> AccountCache { get; set; } = null!;
    [Inject] private ResourceCacheService<SaverResource> SaverCache { get; set; } = null!;
    [Inject] private ResourceCacheService<TransactionResource> TransactionCache { get; set; } = null!;
    [Inject] private ResourceCacheService<CategoryResource> CategoryCache { get; set; } = null!;
    [Inject] private ResourceCacheService<TagResource> TagCache { get; set; } = null!;

    private DataSyncService _sync = null!;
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

            if (!await TryPingAsync(apiKey))
                await LogoutAsync(); // stored key is invalid
            else
                await LoginInternalAsync(apiKey);

            _initialisingFromCache = false;
        }

        IsReady = true;
        _ready.TrySetResult();
    }

    // An installed app is often opened without a connection: only a rejected key logs out. With no network the
    // key is kept and the cached data is used.
    private static async Task<bool> TryPingAsync(string apiKey)
    {
        try
        {
            return await UpBankApiClient.PingAsync(apiKey);
        }
        catch (HttpRequestException)
        {
            return true;
        }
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
        _sync = null!;
        HomeLoanAccountId = null;
        DataIsLoaded = false;
        await LocalStorageService.RemoveItemAsync(StorageKeys.TransactionsCoverageFrom);
        await LocalStorageService.RemoveItemAsync(StorageKeys.TransactionsCoverageByAccount);
        await LocalStorageService.RemoveItemAsync(StorageKeys.CacheAccountStatus);
        _cachedSource = new();
        DataSource = _cachedSource;
        StateHasChanged();

        NavigationManager.NavigateTo("login");
    }

    public async Task FullRefreshAsync(CancellationToken ct = default)
    {
        await _sync.FullRefreshAsync(ct);
        CompleteRefresh();
    }

    public async Task PartialRefreshAsync(CancellationToken ct = default)
    {
        await _sync.PartialRefreshAsync(ct);
        CompleteRefresh();
    }

    private void CompleteRefresh()
    {
        if (_cachedSource.IsLoaded)
            DataIsLoaded = true;
        HomeLoanAccountId = _cachedSource.Accounts.FindHomeLoanAccountId();
        SetStatus(null);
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

        _sync = new(UpBankApiClient, _cachedSource, TransactionCache, AccountCache, SaverCache, CategoryCache, TagCache, LocalStorageService, SetStatus);

        if (await _sync.TryLoadFromCacheAsync())
            DataIsLoaded = true;

        if (DataIsLoaded)
            HomeLoanAccountId = _cachedSource.Accounts.FindHomeLoanAccountId();
        else
            HomeLoanAccountId = await TryFindHomeLoanAccountIdAsync(ct);

        StateHasChanged();
    }

    // Offline with no cache, the lookup fails; carry on signed in so the app still renders (and offers a refresh).
    private async Task<string?> TryFindHomeLoanAccountIdAsync(CancellationToken ct)
    {
        try
        {
            return (await UpBankApiClient.GetAccountsAsync(filterAccountType: AccountTypes.HomeLoan, filterAccountStatus: AccountStatuses.Current, ct: ct)).Data.FirstOrDefault()?.Id;
        }
        catch (HttpRequestException)
        {
            return null;
        }
    }

    public void Dispose()
    {
        UpBankApiClient?.Dispose();
    }
}
