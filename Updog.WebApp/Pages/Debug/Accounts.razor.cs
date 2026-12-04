using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Pages.Debug;

public partial class Accounts
{
    [Inject] private ResourceCacheService<AccountResource> CacheService { get; set; } = null!;

    private readonly List<ResourceFilterDefinition<AccountResource>> _filters = [];

    private List<AccountResource> _all = [];
    private List<AccountResource> _filtered = [];
    private bool _loading = true;
    private DateTimeOffset? _cacheTimestamp;

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        _filters.Add(new("Display Name", a => FilterValues.Single(a.Attributes.DisplayName)));
        _filters.Add(new("Account Type", a => FilterValues.Single(a.Attributes.AccountType)));
        _filters.Add(new("Ownership Type", a => FilterValues.Single(a.Attributes.OwnershipType)));
        _filters.Add(new("Balance Currency", a => FilterValues.Single(a.Attributes.Balance.CurrencyCode)));

        await LoadAsync(ct);
    }

    private async Task LoadAsync(CancellationToken ct, bool forceRefresh = false)
    {
        ct.ThrowIfCancellationRequested();
        _loading = true;
        StateHasChanged();

        try
        {
            // Raw viewer: forceRefresh must hit the live API, not the app's own cache.
            var client = AppState.UpBankApiClient;
            _all = forceRefresh
                ? await CacheService.RefreshAsync(token => client.GetAllAccountsAsync(ct: token), ct)
                : await CacheService.GetOrRefreshAsync(token => client.GetAllAccountsAsync(ct: token), ct);

            ct.ThrowIfCancellationRequested();

            _cacheTimestamp = await CacheService.GetCacheTimestampAsync();

            ResourceFilters.RefreshOptions(_filters, _all);
            ct.ThrowIfCancellationRequested();
            RefreshFiltered();
        }
        finally
        {
            _loading = false;
        }
    }

    private void RefreshFiltered()
    {
        _filtered = ResourceFilters.Apply(_all, _filters);
    }

    private async Task OnRefreshButtonClicked()
    {
        if (DisposalToken.IsCancellationRequested)
            return;

        try
        {
            await LoadAsync(DisposalToken, forceRefresh: true);
        }
        catch (OperationCanceledException) when (DisposalToken.IsCancellationRequested)
        {
            // Expected when component is disposed during refresh.
        }
    }
}
