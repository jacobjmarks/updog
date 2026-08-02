using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Pages.Debug;

public partial class Categories
{
    [CascadingParameter]
    public AppState AppState { get; set; } = null!;

    [Inject] private ResourceCacheService<CategoryResource> CacheService { get; set; } = null!;

    private readonly List<ResourceFilterDefinition<CategoryResource>> _filters = [];

    private List<CategoryResource> _all = [];
    private List<CategoryResource> _filtered = [];
    private bool _loading = true;
    private DateTimeOffset? _cacheTimestamp;

    protected override async Task OnInitializedAsync()
    {
        _filters.Add(new("Name", c => FilterValues.Single(c.Attributes.Name)));
        _filters.Add(new("Parent Category", c => FilterValues.Single(c.Relationships?.Parent?.Data?.Id)));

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
                ? await CacheService.RefreshAsync(ct => GetAllCategoriesAsync(client, ct))
                : await CacheService.GetOrRefreshAsync(ct => GetAllCategoriesAsync(client, ct));

            _cacheTimestamp = await CacheService.GetCacheTimestampAsync();

            ResourceFilters.RefreshOptions(_filters, _all);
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
            yield return category;
    }

    private void RefreshFiltered()
    {
        _filtered = ResourceFilters.Apply(_all, _filters);
    }

    private Task OnRefreshButtonClicked() => LoadAsync(forceRefresh: true);
}
