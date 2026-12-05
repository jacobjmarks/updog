using MudBlazor;
using MudBlazor.Charts;
using Updog.Core.Insights;
using Updog.Core.Models;

namespace Updog.WebApp.Pages;

public partial class InsightsSalary
{
    private static readonly string[] SankeyPalette =
    [
        "#27b070", // salary income
        "#4ab6d9", // other income
        "#f8db42", // good life
        "#fd8839", // personal
        "#c775bf", // home
        "#5792cc", // transport
        "#fafafa", // uncategorized
        "#9ca3af", // unspent
    ];

    private readonly SankeyChartOptions _sankeyOptions = new()
    {
        ChartPalette = SankeyPalette,
        ShowLabels = true,
        ShowNodeValues = false,
        ShowEdgeLabels = false,
        HighlightOnHover = false,
        NodeWidth = 18,
        EdgeOpacity = 0.55,
        MinVerticalSpacing = 14,
    };

    private bool _loading;
    private bool _showNoSalaryFound;
    private bool _includeOtherIncome = true;
    private int _selectedPeriodIndex;
    // Snapshot of the clock when the data was loaded, shared by the fetch window and the calculation.
    private DateTimeOffset _now = DateTimeOffset.Now;

    private bool CanPageLeft => _selectedPeriodIndex < _loadedPeriods.Count - 1;
    private bool CanPageRight => _selectedPeriodIndex > 0;
    private SalaryPeriodView? CurrentPeriod =>
        _loadedPeriods.Count == 0 || _selectedPeriodIndex >= _loadedPeriods.Count ? null : _loadedPeriods[_selectedPeriodIndex];
    private string CurrentPeriodRangeLabel =>
        CurrentPeriod is null
            ? "No salary periods"
            : $"{CurrentPeriod.Start.ToLocalTime():yyyy-MM-dd} to {CurrentPeriod.EndDisplay}";

    private IReadOnlyList<TransactionResource> _transactions = [];
    private Dictionary<string, CategoryResource> _categoriesById = new(StringComparer.Ordinal);
    private readonly List<SalaryPeriodView> _loadedPeriods = [];

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        await LoadBaseDataAsync(ct);
        BuildSalaryInsights();
    }

    private async Task LoadBaseDataAsync(CancellationToken ct)
    {
        _loading = true;
        try
        {
            var categories = (await AppState.DataSource.GetCategoriesAsync(ct)).ToList();
            ct.ThrowIfCancellationRequested();
            _categoriesById = categories.ToDictionary(c => c.Id);

            _now = DateTimeOffset.Now;
            var sixMonthsAgo = _now.AddMonths(-6);
            _transactions = (await AppState.DataSource.GetTransactionsAsync(since: sixMonthsAgo, ct: ct)).ToList();
            ct.ThrowIfCancellationRequested();
        }
        finally
        {
            _loading = false;
        }
    }

    private void OnIncludeOtherIncomeChanged(bool includeOtherIncome)
    {
        _includeOtherIncome = includeOtherIncome;

        if (DisposalToken.IsCancellationRequested)
            return;

        BuildSalaryInsights();
    }

    private void PageLeft()
    {
        if (CanPageLeft)
            _selectedPeriodIndex++;
    }

    private void PageRight()
    {
        if (CanPageRight)
            _selectedPeriodIndex--;
    }

    private void BuildSalaryInsights()
    {
        var periods = SalaryInsightsCalculator.Calculate(
            _transactions, _categoriesById, AppState.HomeLoanAccountId, _includeOtherIncome, _now);

        if (periods.Count == 0)
        {
            _showNoSalaryFound = true;
            _loadedPeriods.Clear();
            _selectedPeriodIndex = 0;
            return;
        }

        _showNoSalaryFound = false;

        var previousPeriodId = CurrentPeriod?.PeriodId;

        _loadedPeriods.Clear();
        _loadedPeriods.AddRange(periods.Select(ToView));

        var retainedIndex = previousPeriodId is null ? -1 : _loadedPeriods.FindIndex(p => p.PeriodId == previousPeriodId);
        _selectedPeriodIndex = retainedIndex >= 0 ? retainedIndex : 0;
    }

    private static SalaryPeriodView ToView(SalaryPeriodInsights period)
    {
        var edges = period.Edges
            .Select(e => new SankeyEdge<double>(e.Source, e.Target, (double)ToDollars(e.Cents)))
            .ToList();

        return new SalaryPeriodView(
            period.Start,
            $"Salary period {period.PeriodNumber}",
            period.Start,
            period.PeriodNumber == 1 ? "now" : period.EndExclusive.ToLocalTime().ToString("yyyy-MM-dd"),
            ToDollars(period.SalaryIncomeCents),
            ToDollars(period.OtherIncomeRawCents),
            ToDollars(period.OtherIncomeIncludedCents),
            ToDollars(period.TotalSpentCents),
            ToDollars(period.RemainingCents),
            edges,
            [new ChartSeries<double> { Name = "Income Flow", Data = edges, TooltipYValueFormat = "C2" }],
            ComputeChartHeight(edges));
    }

    private static decimal ToDollars(long cents) => cents / 100m;

    private static string ComputeChartHeight(IReadOnlyList<SankeyEdge<double>> edges)
    {
        var uniqueNodes = edges
            .SelectMany(e => new[] { e.Source, e.Target })
            .Distinct(StringComparer.Ordinal)
            .Count();

        var height = Math.Clamp(220 + (uniqueNodes * 26), 520, 1400);
        return $"{height}px";
    }

    private static string FormatCurrency(decimal amount) => amount.ToString("C");

    private sealed record SalaryPeriodView(
        DateTimeOffset PeriodId,
        string Title,
        DateTimeOffset Start,
        string EndDisplay,
        decimal SalaryIncome,
        decimal OtherIncomeRaw,
        decimal OtherIncomeIncluded,
        decimal TotalSpent,
        decimal Remaining,
        List<SankeyEdge<double>> Edges,
        List<ChartSeries<double>> ChartSeries,
        string ChartHeight);
}
