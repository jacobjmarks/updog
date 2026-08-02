using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Pages.Debug;

public partial class Tags
{
    [CascadingParameter]
    public AppState AppState { get; set; } = null!;

    [Inject] private ResourceCacheService<TagResource> CacheService { get; set; } = null!;

    private List<TagResource> _all = [];
    private bool _loading = true;
    private DateTimeOffset? _cacheTimestamp;
    private string? _search;

    protected override async Task OnInitializedAsync()
    {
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
                ? await CacheService.RefreshAsync(ct => client.GetAllTagsAsync(ct: ct))
                : await CacheService.GetOrRefreshAsync(ct => client.GetAllTagsAsync(ct: ct));

            _cacheTimestamp = await CacheService.GetCacheTimestampAsync();
        }
        finally
        {
            _loading = false;
        }
    }

    private bool MatchesSearch(TagResource tag)
        => string.IsNullOrEmpty(_search) || tag.Id.Contains(_search, StringComparison.OrdinalIgnoreCase);

    private Task OnRefreshButtonClicked() => LoadAsync(forceRefresh: true);
}
