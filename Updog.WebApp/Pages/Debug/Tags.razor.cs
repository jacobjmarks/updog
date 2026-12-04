using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Pages.Debug;

public partial class Tags
{
    [Inject] private ResourceCacheService<TagResource> CacheService { get; set; } = null!;

    private List<TagResource> _all = [];
    private bool _loading = true;
    private DateTimeOffset? _cacheTimestamp;
    private string? _search;

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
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
                ? await CacheService.RefreshAsync(token => client.GetAllTagsAsync(ct: token), ct)
                : await CacheService.GetOrRefreshAsync(token => client.GetAllTagsAsync(ct: token), ct);

            ct.ThrowIfCancellationRequested();

            _cacheTimestamp = await CacheService.GetCacheTimestampAsync();
        }
        finally
        {
            _loading = false;
        }
    }

    private bool MatchesSearch(TagResource tag)
        => string.IsNullOrEmpty(_search) || tag.Id.Contains(_search, StringComparison.OrdinalIgnoreCase);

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
