using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Pages.Debug;

public partial class Transactions
{
    [Inject] private ResourceCacheService<TransactionResource> CacheService { get; set; } = null!;

    private readonly List<ResourceFilterDefinition<TransactionResource>> _filters = [];

    private List<TransactionResource> _all = [];
    private List<TransactionResource> _filtered = [];
    private bool _loading = true;
    private DateTimeOffset? _cacheTimestamp;
    private InsightsTimeframePreset? _timeframe;
    private string? _homeLoanAccountId;

    private static readonly InsightsTimeframePreset[] TimeframePresets = Enum.GetValues<InsightsTimeframePreset>();

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        _filters.Add(new("Status", t => FilterValues.Single(t.Attributes.Status)));
        _filters.Add(new("Description", t => FilterValues.Single(t.Attributes.Description)));
        _filters.Add(new("Message", t => FilterValues.Single(t.Attributes.Message)));
        _filters.Add(new("Raw Text", t => FilterValues.Single(t.Attributes.RawText)));
        _filters.Add(new("Amount Currency", t => FilterValues.Single(t.Attributes.Amount.CurrencyCode)));
        _filters.Add(new("Foreign Amount Currency", t => FilterValues.Single(t.Attributes.ForeignAmount?.CurrencyCode)));
        _filters.Add(new("Card Purchase Method", t => FilterValues.Single(t.Attributes.CardPurchaseMethod?.Method)));
        _filters.Add(new("Card Number Suffix", t => FilterValues.Single(t.Attributes.CardPurchaseMethod?.CardNumberSuffix)));
        _filters.Add(new("Transaction Type", t => FilterValues.Single(t.Attributes.TransactionType)));
        _filters.Add(new("Is Categorizable", t => FilterValues.Single(t.Attributes.IsCategorizable.ToString())));
        _filters.Add(new("Performing Customer", t => FilterValues.Single(t.Attributes.PerformingCustomer?.DisplayName)));
        _filters.Add(new("Account", t => FilterValues.Single(t.Relationships?.Account?.Data?.Id)));
        _filters.Add(new("Transfer Account", t => FilterValues.Single(t.Relationships?.TransferAccount?.Data?.Id)));
        _filters.Add(new("Category", t => FilterValues.Single(t.Relationships?.Category?.Data?.Id)));
        _filters.Add(new("Parent Category", t => FilterValues.Single(t.Relationships?.ParentCategory?.Data?.Id)));
        _filters.Add(new("Tags", t => FilterValues.Many(t.Relationships?.Tags?.Data?.Select(d => d.Id))));

        _filters.Add(new("Is Internal", t => FilterValues.Single(t.IsInternal(_homeLoanAccountId).ToString()),
            helpText: "Updog's consideration of whether a transaction should not be considered as money which has been either " +
                "gained or lost. For example, this includes transfers between Transaction accounts and Savers."));

        await LoadAsync(ct);
    }

    private async Task LoadAsync(CancellationToken ct, bool forceRefresh = false)
    {
        ct.ThrowIfCancellationRequested();
        _loading = true;
        StateHasChanged();

        try
        {
            var client = AppState.UpBankApiClient;
            var accounts = new List<AccountResource>();
            await foreach (var account in client.GetAllAccountsAsync(ct: ct))
            {
                ct.ThrowIfCancellationRequested();
                accounts.Add(account);
            }
            ct.ThrowIfCancellationRequested();
            _homeLoanAccountId = accounts.Find(a => a.Attributes.AccountType == "HOME_LOAN")?.Id;

            _all = forceRefresh
                ? await CacheService.RefreshAsync(token => client.GetAllTransactionsAsync(ct: token), ct)
                : await CacheService.GetOrRefreshAsync(token => client.GetAllTransactionsAsync(ct: token), ct);

            ct.ThrowIfCancellationRequested();

            _cacheTimestamp = await CacheService.GetCacheTimestampAsync();

            RefreshFiltered(ct);
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnTimeframeChanged(InsightsTimeframePreset? preset)
    {
        _timeframe = preset;
        RefreshFiltered();
    }

    private void RefreshFiltered()
    {
        RefreshFiltered(DisposalToken);
    }

    private void RefreshFiltered(CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
            return;

        var scoped = ScopeToTimeframe(_all, ct);
        if (ct.IsCancellationRequested)
            return;

        ResourceFilters.RefreshOptions(_filters, scoped);
        if (ct.IsCancellationRequested)
            return;

        _filtered = ResourceFilters.Apply(scoped, _filters);
    }

    // Returns _all as-is (no copy) when there's no timeframe to scope by.
    private IReadOnlyList<TransactionResource> ScopeToTimeframe(IReadOnlyList<TransactionResource> transactions, CancellationToken ct)
    {
        if (_timeframe is not { } preset)
            return transactions;

        var (since, until) = InsightsTimeframe.ResolveWindow(preset);
        return transactions.Where(t =>
        {
            ct.ThrowIfCancellationRequested();
            var day = t.Attributes.SettledAt ?? t.Attributes.CreatedAt;
            return (!since.HasValue || day >= since.Value) && (!until.HasValue || day <= until.Value);
        }).ToList();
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
