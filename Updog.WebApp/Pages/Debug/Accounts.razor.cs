using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Pages.Debug;

public partial class Accounts
{
    [CascadingParameter]
    public AppState AppState { get; set; } = null!;

    [Inject] private ResourceCacheService<AccountResource> CacheService { get; set; } = null!;

    private readonly List<ResourceFilterDefinition<AccountResource>> _filters = [];

    private List<AccountResource> _all = [];
    private List<AccountResource> _filtered = [];
    private bool _loading = true;
    private DateTimeOffset? _cacheTimestamp;

    protected override async Task OnInitializedAsync()
    {
        _filters.Add(new("Display Name", a => FilterValues.Single(a.Attributes.DisplayName)));
        _filters.Add(new("Account Type", a => FilterValues.Single(a.Attributes.AccountType)));
        _filters.Add(new("Ownership Type", a => FilterValues.Single(a.Attributes.OwnershipType)));
        _filters.Add(new("Balance Currency", a => FilterValues.Single(a.Attributes.Balance.CurrencyCode)));

        await LoadAsync();
    }

    private async Task LoadAsync(bool forceRefresh = false)
    {
        _loading = true;
        StateHasChanged();

        try
        {
            var client = AppState.UpBankApiClient;
            _all = forceRefresh
                ? await CacheService.RefreshAsync(ct => client.GetAllAccountsAsync(ct: ct))
                : await CacheService.GetOrRefreshAsync(ct => client.GetAllAccountsAsync(ct: ct));

            _cacheTimestamp = await CacheService.GetCacheTimestampAsync();

            ResourceFilters.RefreshOptions(_filters, _all);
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

    private Task OnRefreshButtonClicked() => LoadAsync(forceRefresh: true);
}
