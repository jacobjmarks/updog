using Microsoft.AspNetCore.Components;
using Updog.Core.Models;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public partial class Transactions
{
    [Inject] private NavigationManager NavigationManager { get; set; } = null!;
    private List<TransactionResource> _allFilteredTransactions = [];
    private List<TransactionResource> _transactions = [];
    private IReadOnlyList<AccountResource> _accounts = [];
    private bool _loading = true;
    private int _displayedCount;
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
        StateHasChanged();
    }

    private async Task GetFirstPageAsync(CancellationToken ct = default)
    {
        _loading = true;
        try
        {
            _allFilteredTransactions = (await AppState.DataSource.GetTransactionsAsync(
                accountId: string.IsNullOrEmpty(FilterByAccountId) ? null : FilterByAccountId,
                ct: ct)).ToList();

            ct.ThrowIfCancellationRequested();
            _displayedCount = Math.Min(_resultsPerPage, _allFilteredTransactions.Count);
            _transactions = _allFilteredTransactions.Take(_displayedCount).ToList();
        }
        finally
        {
            _loading = false;
        }
    }

    public Task OnLoadMoreButtonClicked()
    {
        _displayedCount = Math.Min(_displayedCount + _resultsPerPage, _allFilteredTransactions.Count);
        _transactions = _allFilteredTransactions.Take(_displayedCount).ToList();
        return Task.CompletedTask;
    }

    private bool HasMoreTransactions => _displayedCount < _allFilteredTransactions.Count;
}
