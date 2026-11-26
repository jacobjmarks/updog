using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Pages.Debug;

public partial class Categories
{
    [Inject] private ResourceCacheService<CategoryResource> CacheService { get; set; } = null!;

    private readonly List<ResourceFilterDefinition<CategoryResource>> _filters = [];

    private List<CategoryResource> _all = [];
    private List<CategoryResource> _filtered = [];
    private bool _loading = true;
    private DateTimeOffset? _cacheTimestamp;

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        _filters.Add(new("Name", c => FilterValues.Single(c.Attributes.Name)));
        _filters.Add(new("Parent Category", c => FilterValues.Single(c.Relationships?.Parent?.Data?.Id)));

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
                ? await CacheService.RefreshAsync(token => GetAllCategoriesAsync(client, token), ct)
                : await CacheService.GetOrRefreshAsync(token => GetAllCategoriesAsync(client, token), ct);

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

    /// <summary>The /categories endpoint is not paginated; this adapts it to the IAsyncEnumerable shape expected by the cache service.</summary>
    private static async IAsyncEnumerable<CategoryResource> GetAllCategoriesAsync(
        UpBankApiClient client, [EnumeratorCancellation] CancellationToken ct)
    {
        foreach (var category in await client.GetCategoriesAsync(ct: ct))
        {
            ct.ThrowIfCancellationRequested();
            yield return category;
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
