using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public partial class Transactions
{
    [Inject] private NavigationManager NavigationManager { get; set; } = null!;

    public string? PrevPageLink { get; set; }
    public string? NextPageLink { get; set; }

    private List<TransactionResource> _transactions = [];
    private TransactionViewOptions _viewOptions = new();
    private TransactionLookups _lookups = TransactionLookups.Empty;
    private IEnumerable<AccountResource> _accounts = [];
    private bool _loading = true;
    private string? _filterByAccountId = null;
    [SupplyParameterFromQuery(Name = "account")]
    private string? FilterByAccountId
    {
        get => _filterByAccountId;
        set
        {
            if (value != _filterByAccountId)
            {
                _filterByAccountId = value;
                NavigationManager.NavigateTo(
                    NavigationManager.GetUriWithQueryParameter("account", value),
                    replace: true);
            }
        }
    }
    private int _resultsPerPage = 50;

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        await GetAccountsAsync(ct);
        await GetFirstPageAsync(ct);
    }

    private async Task OnAccountFilterChanged(string? account)
    {
        try
        {
            FilterByAccountId = account;
            await GetFirstPageAsync(DisposalToken);
        }
        catch (OperationCanceledException) when (DisposalToken.IsCancellationRequested)
        {
            // Expected when component is disposed during account filter reload.
        }
    }

    private async Task GetAccountsAsync(CancellationToken ct = default)
    {
        _accounts = await AppState.DataSource.GetAccountsAsync(ct);
        var categories = await AppState.DataSource.GetCategoriesAsync(ct);
        _lookups = new TransactionLookups(categories.ToDictionary(c => c.Id), _accounts);
        StateHasChanged();
    }

    private async Task GetFirstPageAsync(CancellationToken ct = default)
    {
        _loading = true;
        try
        {
            // Live API: server-side paging ("load more" follows API page links), not served by IUpBankDataSource.
            var up = AppState.UpBankApiClient;
            PagedResource<TransactionResource> page;
            if (!string.IsNullOrEmpty(FilterByAccountId))
            {
                page = await up.GetTransactionsByAccountAsync(
                    FilterByAccountId,
                    pageSize: _resultsPerPage,
                    filterAccountStatus: AccountStatuses.Current,
                    ct: ct);
            }
            else
            {
                page = await up.GetTransactionsAsync(
                    pageSize: _resultsPerPage,
                    filterAccountStatus: AccountStatuses.Current,
                    ct: ct);
            }

            PrevPageLink = page.Links.Prev;
            NextPageLink = page.Links.Next;

            ct.ThrowIfCancellationRequested();
            _transactions = page.Data.ToList();
        }
        finally
        {
            _loading = false;
        }
    }

    public async Task OnLoadMoreButtonClicked()
    {
        if (NextPageLink == null)
            return;

        _loading = true;
        try
        {
            // Live API: follows the server-provided next-page link.
            var up = AppState.UpBankApiClient;
            var page = await up.GetAsync<PagedResource<TransactionResource>>(NextPageLink, DisposalToken);

            PrevPageLink = page.Links.Prev;
            NextPageLink = page.Links.Next;

            DisposalToken.ThrowIfCancellationRequested();
            _transactions.AddRange(page.Data);
        }
        catch (OperationCanceledException) when (DisposalToken.IsCancellationRequested)
        {
            // Expected when component is disposed during pagination.
        }
        finally
        {
            _loading = false;
        }
    }
}
