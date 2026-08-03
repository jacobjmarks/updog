using Microsoft.AspNetCore.Components;
using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Pages;

public partial class Transactions
{
    [Inject] private NavigationManager NavigationManager { get; set; } = null!;

    private List<TransactionResource> _allFilteredTransactions = [];
    private List<TransactionResource> _transactions = [];
    private IReadOnlyList<AccountResource> _accounts = [];
    private bool _loading = true;
    private int _displayedCount;
    private DateTimeOffset? _requestedSince;
    private bool _historyExhausted;
    private string? _nextPageLink;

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
            _requestedSince = (AppState.DataSource as FetchingDataSource)?.Cache.TransactionCoverageFrom;
            _historyExhausted = AppState.DataSource is not FetchingDataSource;
            _nextPageLink = null;

            await FetchTransactionsAsync(ct);

            ct.ThrowIfCancellationRequested();
            _displayedCount = Math.Min(_resultsPerPage, _allFilteredTransactions.Count);
            _transactions = _allFilteredTransactions.Take(_displayedCount).ToList();
        }
        finally
        {
            _loading = false;
        }
    }

    public async Task OnLoadMoreButtonClicked()
    {
        if (_displayedCount >= _allFilteredTransactions.Count && !_historyExhausted)
        {
            _loading = true;
            try
            {
                await FetchNextApiPageAsync(DisposalToken);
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

        _displayedCount = Math.Min(_displayedCount + _resultsPerPage, _allFilteredTransactions.Count);
        _transactions = _allFilteredTransactions.Take(_displayedCount).ToList();
    }

    private async Task FetchTransactionsAsync(CancellationToken ct)
    {
        _allFilteredTransactions = (await AppState.DataSource.GetTransactionsAsync(
            since: _requestedSince,
            accountId: string.IsNullOrEmpty(FilterByAccountId) ? null : FilterByAccountId,
            ct: ct)).ToList();
    }

    private async Task FetchNextApiPageAsync(CancellationToken ct)
    {
        if (AppState.DataSource is not FetchingDataSource fetching)
        {
            _historyExhausted = true;
            return;
        }

        var accountId = string.IsNullOrEmpty(FilterByAccountId) ? null : FilterByAccountId;
        PagedResource<TransactionResource> page;

        if (!string.IsNullOrEmpty(_nextPageLink))
        {
            page = await AppState.UpBankApiClient.GetAsync<PagedResource<TransactionResource>>(_nextPageLink, ct);
        }
        else
        {
            var until = _allFilteredTransactions.LastOrDefault()?.Attributes.CreatedAt ?? DateTimeOffset.UtcNow;
            page = accountId is null
                ? await AppState.UpBankApiClient.GetTransactionsAsync(pageSize: _resultsPerPage, filterUntil: until, ct: ct)
                : await AppState.UpBankApiClient.GetTransactionsByAccountAsync(accountId, pageSize: _resultsPerPage, filterUntil: until, ct: ct);
        }

        _nextPageLink = page.Links.Next;
        if (_nextPageLink is null)
            _historyExhausted = true;

        var seenIds = _allFilteredTransactions.Select(t => t.Id).ToHashSet();
        var newItems = page.Data.Where(t => seenIds.Add(t.Id)).ToList();
        if (newItems.Count == 0)
            return;

        _allFilteredTransactions.AddRange(newItems);
        await fetching.MergeAndPersistTransactionsAsync(newItems, accountId, ct);
    }

    private bool HasMoreTransactions => _displayedCount < _allFilteredTransactions.Count || !_historyExhausted;
}
