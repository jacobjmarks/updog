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
        var up = AppState.UpBankApiClient;
        var accounts = new List<AccountResource>();
        await foreach (var account in up.GetAllAccountsAsync(ct: ct))
        {
            ct.ThrowIfCancellationRequested();
            accounts.Add(account);
        }
        ct.ThrowIfCancellationRequested();
        _accounts = accounts;
        StateHasChanged();
    }

    private async Task GetFirstPageAsync(CancellationToken ct = default)
    {
        _loading = true;
        try
        {
            var up = AppState.UpBankApiClient;
            PagedResource<TransactionResource> page;
            if (!string.IsNullOrEmpty(FilterByAccountId))
            {
                page = await up.GetTransactionsByAccountAsync(
                    FilterByAccountId,
                    pageSize: _resultsPerPage,
                    ct: ct);
            }
            else
            {
                page = await up.GetTransactionsAsync(
                    pageSize: _resultsPerPage,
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
