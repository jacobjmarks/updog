using MudBlazor;
using MudBlazor.Charts;
using Updog.Core;
using Updog.Core.Insights;
using Updog.Core.Models;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public partial class InsightsSpending
{
    /// <summary>An entry in a category/tag filter select, including the "All" and
    /// "Uncategorized"/"Untagged" sentinel options.</summary>
    private sealed record FilterOption(string Value, string Text, bool IsPrepended = false);

    private const string AllValue = SpendingInsightsCalculator.AllValue;

    private static readonly FilterOption AllOption = new(AllValue, "All", IsPrepended: true);
    private static readonly FilterOption UncategorizedOption = new(SpendingInsightsCalculator.UncategorizedValue, "Uncategorized", IsPrepended: true);
    private static readonly FilterOption UntaggedOption = new(SpendingInsightsCalculator.UntaggedValue, "Untagged", IsPrepended: true);

    private bool _loading = true;
    private InsightsTimeframePreset _preset = InsightsTimeframePreset.Last6Months;

    private IReadOnlyList<CategoryResource> _categories = [];
    private Dictionary<string, CategoryResource> _categoriesById = new(StringComparer.Ordinal);
    private List<FilterOption> _categoryOptions = [AllOption, UncategorizedOption];
    private List<FilterOption> _tagOptions = [AllOption, UntaggedOption];

    private List<AccountResource> _allAccounts = [];
    private List<AccountResource> _selectableAccounts = [];
    private string? _accountId;

    private string _categoryFilter = AllValue;
    private string _tagFilter = AllValue;
    private bool _includeCurrentMonth;

    private bool _categoriesLoadFailed;

    /// <summary>All external (non-transfer/interest) transactions in the current window, unfiltered
    /// by category/tag. Selecting a category/tag filters this in-memory - no extra fetch needed.</summary>
    private List<TransactionResource> _spendableTransactions = [];

    // Window and clock resolved once per load, so filter changes recalculate against the loaded data.
    private DateTimeOffset _now;
    private DateTimeOffset? _since;
    private DateTimeOffset? _until;
    private List<ChartSeries<double>> _spendChartSeries = [];
    private string[] _spendChartLabels = [];
    private readonly StackedBarChartOptions _spendChartOptions = new()
    {
        YAxisFormat = "C0",
        ShowLegend = true,
        ChartPalette = SpendingInsightsCalculator.Buckets.Select(c => c.ColorHex).ToArray(),
        BarWidthRatio = 0.5,
        SeriesSpacingRatio = 0.16,
    };
    private List<TransactionResource> _filteredTransactions = [];
    private TransactionViewOptions _viewOptions = new();
    private TransactionLookups _lookups = TransactionLookups.Empty;
    private bool _hasSpendChartData;
    private decimal _totalSpent;
    private decimal _monthlyAverage;

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        _includeCurrentMonth = SpendingInsightsCalculator.IncludeCurrentMonthByDefault(DateTimeOffset.Now);
        await LoadCategoriesAsync(ct);
        await LoadAccountsAsync(ct);
        _lookups = new TransactionLookups(_categoriesById, _allAccounts);
        await LoadAsync(ct);
    }

    private async Task LoadAccountsAsync(CancellationToken ct)
    {
        _allAccounts = [.. await AppState.DataSource.GetAccountsAsync(ct)];
        _selectableAccounts = SpendingInsightsCalculator.SelectableAccounts(_allAccounts);
        _accountId = SpendingInsightsCalculator.DefaultSelection(_selectableAccounts);
    }

    private async Task OnAccountChanged(string? accountId)
    {
        _accountId = accountId;
        await ReloadAsync();
    }

    private async Task OnPresetChanged(InsightsTimeframePreset preset)
    {
        _preset = preset;
        await ReloadAsync();
    }

    private async Task ReloadAsync()
    {
        try
        {
            if (DisposalToken.IsCancellationRequested)
                return;
            _loading = true;
            StateHasChanged();
            await LoadAsync(DisposalToken);
            StateHasChanged();
        }
        catch (OperationCanceledException) when (DisposalToken.IsCancellationRequested)
        {
            // Expected when component is disposed during timeframe reload.
        }
    }

    private void OnCategoryFilterChanged(string? value)
    {
        _categoryFilter = value ?? AllValue;
        ApplyFilters(DisposalToken);
    }

    private void OnTagFilterChanged(string? value)
    {
        _tagFilter = value ?? AllValue;
        ApplyFilters(DisposalToken);
    }

    private void OnIncludeCurrentMonthChanged(bool includeCurrentMonth)
    {
        _includeCurrentMonth = includeCurrentMonth;
        ApplyFilters(DisposalToken);
    }

    private async Task LoadCategoriesAsync(CancellationToken ct)
    {
        try
        {
            var categories = (await AppState.DataSource.GetCategoriesAsync(ct)).ToList();
            ct.ThrowIfCancellationRequested();
            _categories = categories;
            _categoriesById = categories.ToDictionary(c => c.Id);
            _categoryOptions =
            [
                AllOption,
                UncategorizedOption,
                .. SpendingInsightsCalculator.OrderCategories(_categories, ct).Select(c => new FilterOption(c.Id, CategoryDisplayName(c))),
            ];
            _categoriesLoadFailed = _categories.Count == 0;
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            // Expected when component is disposed during category load.
        }
        catch (Exception ex)
        {
            _categoriesLoadFailed = true;
            await Console.Error.WriteLineAsync($"Failed to load categories: {ex}");
        }
    }

    private static string CategoryDisplayName(CategoryResource category) =>
        category.Relationships?.Parent?.Data != null ? $"— {category.Attributes.Name}" : category.Attributes.Name;

    private async Task LoadAsync(CancellationToken ct)
    {
        _loading = true;
        try
        {
            _now = DateTimeOffset.Now;
            (_since, _until) = InsightsTimeframe.ResolveWindow(_preset, _now);
            var selected = _accountId == SpendingInsightsCalculator.AllTransactionalValue
                ? SpendingInsightsCalculator.TransactionalAccounts(_selectableAccounts)
                : [.. _selectableAccounts.Where(a => a.Id == _accountId)];

            var transactions = new List<TransactionResource>();
            foreach (var account in selected)
            {
                transactions.AddRange(await AppState.DataSource.GetTransactionsAsync(_since, _until, account.Id, ct));
                ct.ThrowIfCancellationRequested();
            }

            _spendableTransactions = selected.Count == 0
                ? []
                : SpendingInsightsCalculator.Spendable(transactions, selected[0], _allAccounts);

            var tags = SpendingInsightsCalculator.TagIds(_spendableTransactions);
            _tagOptions = [AllOption, UntaggedOption, .. tags.Select(t => new FilterOption(t, t))];

            // Reset filters that no longer resolve to an available option after a window change.
            if (!_categoryOptions.Any(o => o.Value == _categoryFilter))
                _categoryFilter = AllValue;
            if (!_tagOptions.Any(o => o.Value == _tagFilter))
                _tagFilter = AllValue;

            ApplyFilters(ct);
        }
        finally
        {
            _loading = false;
        }
    }

    private void ApplyFilters(CancellationToken ct)
    {
        if (ct.IsCancellationRequested)
            return;

        var insights = SpendingInsightsCalculator.Calculate(
            _spendableTransactions, _categoriesById, _categoryFilter, _tagFilter, _since, _until, _now, _includeCurrentMonth);

        _filteredTransactions = [.. insights.Transactions];
        _spendChartLabels = insights.Months.Select(m => m.ToString("MMM ''yy")).ToArray();
        _spendChartSeries = insights.Series
            .Select(series => new ChartSeries<double>
            {
                Name = series.Bucket.DisplayName,
                Data = series.MonthlyTotals.Select(t => (double)t).ToArray(),
                TooltipYValueFormat = "C",
            })
            .ToList();

        _hasSpendChartData = insights.HasAnySpending;
        _totalSpent = insights.TotalSpent;
        _monthlyAverage = insights.MonthlyAverage;
    }

    private static string FormatCurrency(decimal amount) => amount.ToString("C");
}
