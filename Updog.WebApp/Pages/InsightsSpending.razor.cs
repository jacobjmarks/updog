using MudBlazor;
using MudBlazor.Charts;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public partial class InsightsSpending
{
    /// <summary>An entry in a category/tag filter select, including the "All" and
    /// "Uncategorized"/"Untagged" sentinel options.</summary>
    private sealed record FilterOption(string Value, string Text, bool IsPrepended = false);

    private const string AllValue = "";
    private const string UncategorizedValue = "__uncategorized__";
    private const string UntaggedValue = "__untagged__";

    private static readonly FilterOption AllOption = new(AllValue, "All", IsPrepended: true);
    private static readonly FilterOption UncategorizedOption = new(UncategorizedValue, "Uncategorized", IsPrepended: true);
    private static readonly FilterOption UntaggedOption = new(UntaggedValue, "Untagged", IsPrepended: true);

    private const string GoodLifeBucket = "good life";
    private const string PersonalBucket = "personal";
    private const string HomeBucket = "home";
    private const string TransportBucket = "transport";
    private const string UncategorizedBucket = "uncategorized";

    private static readonly CategoryBucketDefinition[] CategoryBuckets =
    [
        new(GoodLifeBucket, "Good life", "#f8db42"),
        new(PersonalBucket, "Personal", "#fd8839"),
        new(HomeBucket, "Home", "#c775bf"),
        new(TransportBucket, "Transport", "#5792cc"),
        new(UncategorizedBucket, "Uncategorized", "#fafafa"),
    ];

    private bool _loading = true;
    private InsightsTimeframePreset _preset = InsightsTimeframePreset.Last6Months;

    private IReadOnlyList<CategoryResource> _categories = [];
    private Dictionary<string, CategoryResource> _categoriesById = new(StringComparer.Ordinal);
    private List<FilterOption> _categoryOptions = [AllOption, UncategorizedOption];
    private List<FilterOption> _tagOptions = [AllOption, UntaggedOption];

    private string _categoryFilter = AllValue;
    private string _tagFilter = AllValue;

    private bool _categoriesLoadFailed;

    /// <summary>All external (non-transfer/interest) transactions in the current window, unfiltered
    /// by category/tag. Selecting a category/tag filters this in-memory - no extra fetch needed.</summary>
    private List<TransactionResource> _spendableTransactions = [];

    private List<ChartSeries<double>> _spendChartSeries = [];
    private string[] _spendChartLabels = [];
    private readonly StackedBarChartOptions _spendChartOptions = new()
    {
        YAxisFormat = "C0",
        ShowLegend = true,
        ChartPalette = CategoryBuckets.Select(c => c.ColorHex).ToArray(),
        BarWidthRatio = 0.5,
        SeriesSpacingRatio = 0.16,
    };
    private List<TransactionResource> _filteredTransactions = [];
    private bool _hasSpendChartData;
    private decimal _totalSpent;
    private decimal _monthlyAverage;

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        await LoadCategoriesAsync(ct);
        await LoadAsync(ct);
    }

    private async Task OnPresetChanged(InsightsTimeframePreset preset)
    {
        try
        {
            _preset = preset;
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
                .. OrderedCategories(ct).Select(c => new FilterOption(c.Id, CategoryDisplayName(c))),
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

    /// <summary>Top-level categories first, each immediately followed by its children, all alphabetical.</summary>
    private List<CategoryResource> OrderedCategories(CancellationToken ct)
    {
        var categoriesById = _categories.ToDictionary(c => c.Id);
        var childrenByParent = _categories
            .Where(c => c.Relationships?.Parent?.Data != null)
            .ToLookup(c => c.Relationships!.Parent!.Data!.Id);

        // Treat categories whose parent is missing from the current payload as roots.
        var parents = _categories
            .Where(c => c.Relationships?.Parent?.Data is not { } parent || !categoriesById.ContainsKey(parent.Id));

        var ordered = new List<CategoryResource>();
        var visited = new HashSet<string>(StringComparer.Ordinal);

        void AddSubtree(CategoryResource node)
        {
            ct.ThrowIfCancellationRequested();
            if (!visited.Add(node.Id))
                return;

            ordered.Add(node);
            foreach (var child in childrenByParent[node.Id])
                AddSubtree(child);
        }

        foreach (var parent in parents)
            AddSubtree(parent);

        // Include any unvisited categories to avoid silently dropping malformed/cyclic data.
        foreach (var category in _categories)
            AddSubtree(category);

        return ordered;
    }

    private static string CategoryDisplayName(CategoryResource category) =>
        category.Relationships?.Parent?.Data != null ? $"— {category.Attributes.Name}" : category.Attributes.Name;

    private async Task LoadAsync(CancellationToken ct)
    {
        _loading = true;
        try
        {
            var (since, until) = InsightsTimeframe.ResolveWindow(_preset);
            var allTransactions = (await AppState.DataSource.GetTransactionsAsync(since, until, ct: ct)).ToList();
            ct.ThrowIfCancellationRequested();

            var up = AppState.UpBankApiClient;
            var homeLoanAccountId = (await up.GetAllAccountsAsync(ct: ct).ToListAsync(ct))
                .FirstOrDefault(a => a.Attributes.AccountType == AccountTypes.HomeLoan)?.Id;

            _spendableTransactions = [.. allTransactions.Where(t => !t.IsInternal(homeLoanAccountId))];

            var tags = _spendableTransactions
                .SelectMany(t => t.Relationships?.Tags?.Data ?? [])
                .Select(t => t.Id)
                .Distinct()
                .OrderBy(t => t, StringComparer.OrdinalIgnoreCase);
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

        IEnumerable<TransactionResource> filtered = _spendableTransactions;

        filtered = _categoryFilter switch
        {
            AllValue => filtered,
            UncategorizedValue => filtered.Where(t => t.Relationships?.Category?.Data == null),
            _ => filtered.Where(t =>
                t.Relationships?.Category?.Data?.Id == _categoryFilter
                || t.Relationships?.ParentCategory?.Data?.Id == _categoryFilter),
        };

        filtered = _tagFilter switch
        {
            AllValue => filtered,
            UntaggedValue => filtered.Where(t => t.Relationships?.Tags?.Data is not { Count: > 0 }),
            _ => filtered.Where(t => t.Relationships?.Tags?.Data.Exists(tag => tag.Id == _tagFilter) == true),
        };

        _filteredTransactions = filtered
            .Where(t => t.Attributes.Amount.ValueInBaseUnits < 0)
            .OrderByDescending(t => t.Attributes.CreatedAt)
            .ToList();

        if (ct.IsCancellationRequested)
            return;

        var (since, until) = InsightsTimeframe.ResolveWindow(_preset);
        var today = DateOnly.FromDateTime(DateTime.Now);
        var startMonth = since.HasValue
            ? new DateOnly(since.Value.Year, since.Value.Month, 1)
            : EarliestMonth(_filteredTransactions, today);
        var endMonth = until.HasValue
            ? new DateOnly(until.Value.Year, until.Value.Month, 1)
            : new DateOnly(today.Year, today.Month, 1);

        var months = MonthsInRange(startMonth, endMonth);
        var spendSummary = ComputeMonthlySpendingByCategory(_filteredTransactions, months, ClassifyCategoryBucket);

        _spendChartLabels = months.Select(m => m.ToString("MMM ''yy")).ToArray();
        _spendChartSeries = CategoryBuckets
            .Select(bucket =>
            {
                var monthTotals = spendSummary.MonthlyTotalsByBucket[bucket.Key];
                return new ChartSeries<double>
                {
                    Name = bucket.DisplayName,
                    Data = monthTotals.Select(t => (double)t).ToArray(),
                    TooltipYValueFormat = "C",
                };
            })
            .ToList();

        _hasSpendChartData = spendSummary.HasAnySpending;
        _totalSpent = spendSummary.TotalSpent;
        _monthlyAverage = months.Count > 0 ? _totalSpent / months.Count : 0m;
    }

    private static DateOnly EarliestMonth(IReadOnlyList<TransactionResource> transactions, DateOnly fallback)
    {
        if (transactions.Count == 0)
            return fallback;
        var earliest = transactions.Min(t => t.Attributes.CreatedAt.LocalDateTime);
        return new DateOnly(earliest.Year, earliest.Month, 1);
    }

    private static List<DateOnly> MonthsInRange(DateOnly startMonth, DateOnly endMonth)
    {
        var months = new List<DateOnly>();
        for (var cursor = startMonth; cursor <= endMonth; cursor = cursor.AddMonths(1))
            months.Add(cursor);
        return months;
    }

    private static string FormatCurrency(decimal amount) => amount.ToString("C");

    private string ClassifyCategoryBucket(TransactionResource transaction)
    {
        var categoryId = transaction.Relationships?.Category?.Data?.Id;
        if (string.IsNullOrWhiteSpace(categoryId))
            return UncategorizedBucket;

        if (!_categoriesById.TryGetValue(categoryId, out var category))
            return UncategorizedBucket;

        var top = category;
        while (top.Relationships?.Parent?.Data is { } parent && _categoriesById.TryGetValue(parent.Id, out var parentCategory))
            top = parentCategory;

        return top.Attributes.Name.Trim().ToLowerInvariant() switch
        {
            GoodLifeBucket => GoodLifeBucket,
            PersonalBucket => PersonalBucket,
            HomeBucket => HomeBucket,
            TransportBucket => TransportBucket,
            _ => UncategorizedBucket,
        };
    }

    private static SpendSummary ComputeMonthlySpendingByCategory(
        IEnumerable<TransactionResource> transactions, IReadOnlyList<DateOnly> months, Func<TransactionResource, string> bucketSelector)
    {
        var monthIndex = months
            .Select((month, index) => (month, index))
            .ToDictionary(x => x.month, x => x.index);

        var totals = CategoryBuckets.ToDictionary(c => c.Key, _ => new decimal[months.Count]);
        decimal totalSpent = 0m;

        foreach (var transaction in transactions.Where(t => t.Attributes.Amount.ValueInBaseUnits < 0))
        {
            var month = MonthStart(transaction);
            if (!monthIndex.TryGetValue(month, out var index))
                continue;

            var bucket = bucketSelector(transaction);
            if (!totals.TryGetValue(bucket, out var bucketTotals))
                bucketTotals = totals[UncategorizedBucket];

            var amount = Math.Abs(transaction.Attributes.Amount.ValueInBaseUnits) / 100m;
            bucketTotals[index] += amount;
            totalSpent += amount;
        }

        return new SpendSummary(totals, totalSpent, totalSpent > 0m);
    }

    private sealed record CategoryBucketDefinition(string Key, string DisplayName, string ColorHex);
    private sealed record SpendSummary(Dictionary<string, decimal[]> MonthlyTotalsByBucket, decimal TotalSpent, bool HasAnySpending);

    private static DateOnly MonthStart(TransactionResource t)
    {
        var date = t.Attributes.CreatedAt.LocalDateTime;
        return new DateOnly(date.Year, date.Month, 1);
    }
}
