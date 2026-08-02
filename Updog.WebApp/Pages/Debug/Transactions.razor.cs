using Microsoft.AspNetCore.Components;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Pages.Debug;

public partial class Transactions
{
    [CascadingParameter]
    public AppState AppState { get; set; } = null!;

    [Inject] private ResourceCacheService<TransactionResource> CacheService { get; set; } = null!;

    private readonly List<ResourceFilterDefinition<TransactionResource>> _filters = [];

    private List<TransactionResource> _all = [];
    private List<TransactionResource> _filtered = [];
    private bool _loading = true;
    private DateTimeOffset? _cacheTimestamp;

    protected override async Task OnInitializedAsync()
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
        _filters.Add(new("Category", t => FilterValues.Single(t.Relationships?.Category?.Data?.Id)));
        _filters.Add(new("Parent Category", t => FilterValues.Single(t.Relationships?.ParentCategory?.Data?.Id)));
        _filters.Add(new("Transfer Account", t => FilterValues.Single(t.Relationships?.TransferAccount?.Data?.Id)));
        _filters.Add(new("Tags", t => FilterValues.Many(t.Relationships?.Tags?.Data?.Select(d => d.Id))));

        _filters.Add(new("Is Internal", t => FilterValues.Single(t.IsInternal().ToString()),
            helpText: "Updog's consideration of whether a transaction should not be considered as money which has been either " +
                "gained or lost. For example, this includes transfers between Transaction accounts and Savers."));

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
                ? await CacheService.RefreshAsync(ct => client.GetAllTransactionsAsync(ct: ct))
                : await CacheService.GetOrRefreshAsync(ct => client.GetAllTransactionsAsync(ct: ct));

            _cacheTimestamp = await CacheService.GetCacheTimestampAsync();

            ResourceFilters.RefreshOptions(_filters, _all);
            RefreshFiltered();
        }
        finally
        {
            _loading = false;
        }
    }

    private void RefreshFiltered()
    {
        _filtered = ResourceFilters.Apply(_all, _filters);
    }

    private Task OnRefreshButtonClicked() => LoadAsync(forceRefresh: true);
}
