using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;
using Microsoft.AspNetCore.Components;

namespace Updog.WebApp.Pages;

public sealed partial class DataManagement : AuthenticatedPageBase
{
    [Inject] private ResourceCacheService<AccountResource> AccountCache { get; set; } = null!;
    [Inject] private ResourceCacheService<SaverResource> SaverCache { get; set; } = null!;
    [Inject] private ResourceCacheService<TransactionResource> TransactionCache { get; set; } = null!;
    [Inject] private ResourceCacheService<CategoryResource> CategoryCache { get; set; } = null!;
    [Inject] private ResourceCacheService<TagResource> TagCache { get; set; } = null!;

    private sealed record ResourceRow(string Name, int Count, DateTimeOffset? UpdatedAt);

    private List<ResourceRow> _resources = [];
    private bool _refreshing;

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct) =>
        await LoadDisplayDataAsync();

    private async Task LoadDisplayDataAsync()
    {
        var source = ((FetchingDataSource)AppState.DataSource).Cache;

        var tsTimestamp = TransactionCache.GetCacheTimestampAsync();
        var acTimestamp = AccountCache.GetCacheTimestampAsync();
        var svTimestamp = SaverCache.GetCacheTimestampAsync();
        var catTimestamp = CategoryCache.GetCacheTimestampAsync();
        var tagTimestamp = TagCache.GetCacheTimestampAsync();
        await Task.WhenAll(tsTimestamp, acTimestamp, svTimestamp, catTimestamp, tagTimestamp);

        _resources =
        [
            new("Transactions", source.Transactions.Count, await tsTimestamp),
            new("Accounts",     source.Accounts.Count,     await acTimestamp),
            new("Savers",       source.Savers.Count,       await svTimestamp),
            new("Categories",   source.Categories.Count,   await catTimestamp),
            new("Tags",         source.Tags.Count,         await tagTimestamp),
        ];
    }

    private async Task OnFullRefreshClicked()
    {
        _refreshing = true;
        try
        {
            await Task.WhenAll(ResourceCaches().Select(c => c.ClearAsync()));
            await AppState.FullRefreshAsync(DisposalToken);
            await LoadDisplayDataAsync();
        }
        catch (OperationCanceledException) when (DisposalToken.IsCancellationRequested) { /* disposal */ }
        finally
        {
            _refreshing = false;
        }
    }

    private async Task OnQuickUpdateClicked()
    {
        _refreshing = true;
        try
        {
            await AppState.PartialRefreshAsync(DisposalToken);
            await LoadDisplayDataAsync();
        }
        catch (OperationCanceledException) when (DisposalToken.IsCancellationRequested) { /* disposal */ }
        finally
        {
            _refreshing = false;
        }
    }

    // Avoids a direct IEnumerable<IResourceCacheService> injection that conflicts with AppState's injection.
    private IEnumerable<IResourceCacheService> ResourceCaches() =>
        [AccountCache, SaverCache, TransactionCache, CategoryCache, TagCache];
}
