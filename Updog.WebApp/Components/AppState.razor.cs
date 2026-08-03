using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.WebApp.Services;

namespace Updog.WebApp.Components;

public sealed partial class AppState : IDisposable
{
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    private readonly TaskCompletionSource _ready = new();

    public bool IsReady { get; private set; } = false;
    public bool UserIsLoggedIn { get; private set; } = false;
    public UpBankApiClient UpBankApiClient { get; private set; } = null!;
    public bool UserHasHomeLoanAccount { get; private set; } = false;

    [Inject] private SessionStorageService SessionStorageService { get; set; } = null!;
    [Inject] private LocalStorageService LocalStorageService { get; set; } = null!;
    [Inject] private NavigationManager NavigationManager { get; set; } = null!;
    [Inject] private IEnumerable<IResourceCacheService> ResourceCaches { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        var apiKey = await LocalStorageService.GetItemAsync<string>("api-key")
            ?? await SessionStorageService.GetItemAsync<string>("api-key");

        if (!string.IsNullOrEmpty(apiKey))
        {
            if (!await UpBankApiClient.PingAsync(apiKey))
                await LogoutAsync(); // stored key is invalid
            else
                await LoginInternalAsync(apiKey);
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
            await LocalStorageService.SetItemAsync("api-key", apiKey);
        else
            await SessionStorageService.SetItemAsync("api-key", apiKey);

        await LoginInternalAsync(apiKey, ct);
        return true;
    }

    public async Task LogoutAsync()
    {
        await LocalStorageService.RemoveItemAsync("api-key");
        await SessionStorageService.RemoveItemAsync("api-key");
        await Task.WhenAll(ResourceCaches.Select(c => c.ClearAsync()));

        UserIsLoggedIn = false;
        UpBankApiClient = null!;
        UserHasHomeLoanAccount = false;
        StateHasChanged();

        NavigationManager.NavigateTo("login");
    }

    private async Task LoginInternalAsync(string apiKey, CancellationToken ct = default)
    {
        UserIsLoggedIn = true;
        UpBankApiClient = new(apiKey);
        UserHasHomeLoanAccount = (await UpBankApiClient.GetAccountsAsync(filterAccountType: "HOME_LOAN", ct: ct)).Data.Any();
        StateHasChanged();
    }

    public void Dispose()
    {
        UpBankApiClient?.Dispose();
    }
}
