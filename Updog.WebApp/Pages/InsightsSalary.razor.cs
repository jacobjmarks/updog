using MudBlazor;
using MudBlazor.Charts;
using Updog.Core;
using Updog.Core.Models;

namespace Updog.WebApp.Pages;

public partial class InsightsSalary
{
    private const int MaxPeriodsToLoad = 3;
    private const string SalaryTransactionType = TransactionTypes.Salary;
    private const string UncategorizedBucket = "uncategorized";

    private const string IncomeSalaryNode = "Income (Salary)";
    private const string IncomeOtherNode = "Income (Other)";
    private const string SpentNode = "Spent";
    private const string UnspentNode = "Unspent";

    private const string UncategorizedDisplay = "Uncategorized";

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

    private bool CanPageLeft => _selectedPeriodIndex < _loadedPeriods.Count - 1;
    private bool CanPageRight => _selectedPeriodIndex > 0;
    private SalaryPeriodInsights? CurrentPeriod =>
        _loadedPeriods.Count == 0 || _selectedPeriodIndex >= _loadedPeriods.Count ? null : _loadedPeriods[_selectedPeriodIndex];
    private string CurrentPeriodRangeLabel =>
        CurrentPeriod is null
            ? "No salary periods"
            : $"{CurrentPeriod.Start.ToLocalTime():yyyy-MM-dd} to {CurrentPeriod.EndDisplay}";

    private IReadOnlyList<TransactionResource> _transactions = [];
    private Dictionary<string, CategoryResource> _categoriesById = new(StringComparer.Ordinal);
    private Dictionary<string, string> _categoryNamesById = new(StringComparer.Ordinal);
    private List<TransactionResource> _salaryMatches = [];
    private readonly List<SalaryPeriodInsights> _loadedPeriods = [];

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        await LoadBaseDataAsync(ct);
        await BuildSalaryInsightsAsync(ct);
    }

    private async Task LoadBaseDataAsync(CancellationToken ct)
    {
        _loading = true;
        try
        {
            var categories = (await AppState.DataSource.GetCategoriesAsync(ct)).ToList();
            ct.ThrowIfCancellationRequested();
            _categoriesById = categories.ToDictionary(c => c.Id);
            _categoryNamesById = categories.ToDictionary(c => c.Id, c => c.Attributes.Name, StringComparer.Ordinal);

            var sixMonthsAgo = DateTimeOffset.Now.AddMonths(-6);
            var allTransactions = (await AppState.DataSource.GetTransactionsAsync(since: sixMonthsAgo, ct: ct)).ToList();
            ct.ThrowIfCancellationRequested();

            var up = AppState.UpBankApiClient;
            var homeLoanAccountId = (await up.GetAllAccountsAsync(ct: ct).ToListAsync(ct))
                .FirstOrDefault(a => a.Attributes.AccountType == AccountTypes.HomeLoan)?.Id;

            _transactions = [.. allTransactions.Where(t => !t.IsInternal(homeLoanAccountId))];
        }
        finally
        {
            _loading = false;
        }
    }

    private async Task OnIncludeOtherIncomeChanged(bool includeOtherIncome)
    {
        _includeOtherIncome = includeOtherIncome;

        try
        {
            if (DisposalToken.IsCancellationRequested)
                return;

            _loading = true;
            StateHasChanged();

            await BuildSalaryInsightsAsync(DisposalToken);
            StateHasChanged();
        }
        catch (OperationCanceledException) when (DisposalToken.IsCancellationRequested)
        {
            // Expected when component is disposed.
        }
        finally
        {
            _loading = false;
        }
    }

    private void PageLeft()
    {
        if (!CanPageLeft)
            return;

        _selectedPeriodIndex++;
    }

    private void PageRight()
    {
        if (!CanPageRight)
            return;

        _selectedPeriodIndex--;
    }

    private Task BuildSalaryInsightsAsync(CancellationToken ct)
    {
        _salaryMatches = _transactions
            .Where(t => t.Attributes.Amount.ValueInBaseUnits > 0
                && string.Equals(t.Attributes.TransactionType, SalaryTransactionType, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(t => t.Attributes.CreatedAt)
            .ToList();

        if (_salaryMatches.Count == 0)
        {
            _showNoSalaryFound = true;
            _loadedPeriods.Clear();
            _selectedPeriodIndex = 0;
            return Task.CompletedTask;
        }

        _showNoSalaryFound = false;

        var requestedCount = Math.Min(MaxPeriodsToLoad, _salaryMatches.Count);
        var periods = new List<SalaryPeriodInsights>(requestedCount);

        for (var i = 0; i < requestedCount; i++)
        {
            ct.ThrowIfCancellationRequested();

            var start = _salaryMatches[i].Attributes.CreatedAt;
            var endExclusive = i == 0 ? DateTimeOffset.Now : _salaryMatches[i - 1].Attributes.CreatedAt;

            var periodTransactions = _transactions
                .Where(t => t.Attributes.CreatedAt >= start && t.Attributes.CreatedAt < endExclusive)
                .ToList();

            periods.Add(BuildPeriodInsights(i + 1, start, endExclusive, periodTransactions));
        }

        var previousPeriodId = CurrentPeriod?.PeriodId;

        _loadedPeriods.Clear();
        _loadedPeriods.AddRange(periods);

        if (previousPeriodId is not null)
        {
            var retainedIndex = _loadedPeriods.FindIndex(p => p.PeriodId == previousPeriodId);
            _selectedPeriodIndex = retainedIndex >= 0 ? retainedIndex : 0;
        }
        else
        {
            _selectedPeriodIndex = 0;
        }

        return Task.CompletedTask;
    }

    private SalaryPeriodInsights BuildPeriodInsights(
        int periodNumber,
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        IReadOnlyList<TransactionResource> periodTransactions)
    {
        long salaryIncomeCents = 0;
        long otherIncomeRawCents = 0;
        long totalSpentCents = 0;
        long uncategorizedSpentCents = 0;
        var parentTotalsCents = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var parentDisplayNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var childTotalsByParentCents = new Dictionary<string, Dictionary<string, long>>(StringComparer.OrdinalIgnoreCase);
        var childDisplayByParent = new Dictionary<string, Dictionary<string, string>>(StringComparer.OrdinalIgnoreCase);

        foreach (var transaction in periodTransactions)
        {
            var cents = (long)transaction.Attributes.Amount.ValueInBaseUnits;

            if (cents > 0)
            {
                if (string.Equals(transaction.Attributes.TransactionType, SalaryTransactionType, StringComparison.OrdinalIgnoreCase))
                    salaryIncomeCents += cents;
                else
                    otherIncomeRawCents += cents;
                continue;
            }

            if (cents >= 0)
                continue;

            var amountCents = Math.Abs(cents);
            totalSpentCents += amountCents;

            // Explicitly treat missing/unresolvable category mapping as Uncategorized.
            if (!HasResolvableCategory(transaction))
            {
                uncategorizedSpentCents += amountCents;
                continue;
            }

            if (!TryResolveCategoryPath(transaction, out var categoryPath))
                continue;

            parentDisplayNames[categoryPath.ParentKey] = categoryPath.ParentDisplay;

            if (!childDisplayByParent.TryGetValue(categoryPath.ParentKey, out var childDisplay))
            {
                childDisplay = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                childDisplayByParent[categoryPath.ParentKey] = childDisplay;
            }
            childDisplay[categoryPath.ChildKey] = categoryPath.ChildDisplay;

            if (!childTotalsByParentCents.TryGetValue(categoryPath.ParentKey, out var childTotals))
            {
                childTotals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                childTotalsByParentCents[categoryPath.ParentKey] = childTotals;
            }
            childTotals[categoryPath.ChildKey] = childTotals.GetValueOrDefault(categoryPath.ChildKey) + amountCents;

            parentTotalsCents[categoryPath.ParentKey] = parentTotalsCents.GetValueOrDefault(categoryPath.ParentKey) + amountCents;
        }

        // Uncategorized is built from transactions that had no resolvable category.
        if (uncategorizedSpentCents > 0)
        {
            parentTotalsCents[UncategorizedBucket] = parentTotalsCents.GetValueOrDefault(UncategorizedBucket) + uncategorizedSpentCents;
            parentDisplayNames[UncategorizedBucket] = UncategorizedDisplay;

            if (!childTotalsByParentCents.TryGetValue(UncategorizedBucket, out var uncategorizedChildTotals))
            {
                uncategorizedChildTotals = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
                childTotalsByParentCents[UncategorizedBucket] = uncategorizedChildTotals;
            }
            uncategorizedChildTotals[UncategorizedBucket] =
                uncategorizedChildTotals.GetValueOrDefault(UncategorizedBucket) + uncategorizedSpentCents;

            if (!childDisplayByParent.TryGetValue(UncategorizedBucket, out var uncategorizedDisplay))
            {
                uncategorizedDisplay = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                childDisplayByParent[UncategorizedBucket] = uncategorizedDisplay;
            }
            uncategorizedDisplay[UncategorizedBucket] = UncategorizedDisplay;
        }

        var includedOtherIncomeCents = _includeOtherIncome ? otherIncomeRawCents : 0L;
        var totalIncomeCents = salaryIncomeCents + includedOtherIncomeCents;
        var remainingCents = totalIncomeCents - totalSpentCents;

        var flowSpentCents = Math.Min(totalSpentCents, totalIncomeCents);
        var flowUnspentCents = Math.Max(totalIncomeCents - totalSpentCents, 0L);
        var flowCategoriesCents = totalSpentCents > 0 && flowSpentCents < totalSpentCents
            ? ScaleParentTotals(parentTotalsCents, flowSpentCents)
            : parentTotalsCents;

        var flowChildrenCents = totalSpentCents > 0 && flowSpentCents < totalSpentCents
            ? ScaleChildTotals(childTotalsByParentCents, flowCategoriesCents)
            : childTotalsByParentCents;

        if (uncategorizedSpentCents > 0)
            EnsureBucketVisibleAfterScaling(UncategorizedBucket, flowCategoriesCents, flowChildrenCents);

        var edges = BuildEdges(
            salaryIncomeCents,
            includedOtherIncomeCents,
            flowSpentCents,
            flowUnspentCents,
            flowCategoriesCents,
            parentDisplayNames,
            flowChildrenCents,
            childDisplayByParent);
        var chartSeries = BuildChartSeries(edges);
        var chartHeight = ComputeChartHeight(edges);

        var endDisplay = periodNumber == 1
            ? "now"
            : endExclusive.ToLocalTime().ToString("yyyy-MM-dd");

        return new SalaryPeriodInsights(
            start,
            $"Salary period {periodNumber}",
            start,
            endDisplay,
            ToDollars(salaryIncomeCents),
            ToDollars(otherIncomeRawCents),
            ToDollars(includedOtherIncomeCents),
            ToDollars(totalSpentCents),
            ToDollars(remainingCents),
            edges,
                chartSeries,
                chartHeight);
    }

    private static List<ChartSeries<double>> BuildChartSeries(List<SankeyEdge<double>> edges)
    {
        return
        [
            new ChartSeries<double>
            {
                Name = "Income Flow",
                Data = edges,
                TooltipYValueFormat = "C2",
            }
        ];
    }

    private static List<SankeyEdge<double>> BuildEdges(
        long salaryIncomeCents,
        long otherIncomeCents,
        long flowSpentCents,
        long flowUnspentCents,
        IReadOnlyDictionary<string, long> parentTotalsCents,
        IReadOnlyDictionary<string, string> parentDisplayNames,
        IReadOnlyDictionary<string, Dictionary<string, long>> childTotalsByParentCents,
        IReadOnlyDictionary<string, Dictionary<string, string>> childDisplayByParent)
    {
        var edges = new List<SankeyEdge<double>>();

        var totalIncomeCents = salaryIncomeCents + otherIncomeCents;
        var incomeSalaryNode = NodeWithAmount(IncomeSalaryNode, salaryIncomeCents);
        var incomeOtherNode = NodeWithAmount(IncomeOtherNode, otherIncomeCents);
        var spentNode = NodeWithAmount(SpentNode, flowSpentCents);
        var unspentNode = NodeWithAmount(UnspentNode, flowUnspentCents);

        // Always materialize these core nodes even when values are zero.
        var salarySpentShareCents = totalIncomeCents > 0 ? ProportionalShare(flowSpentCents, salaryIncomeCents, totalIncomeCents) : 0L;
        var salaryUnspentShareCents = totalIncomeCents > 0 ? ProportionalShare(flowUnspentCents, salaryIncomeCents, totalIncomeCents) : 0L;
        edges.Add(new SankeyEdge<double>(incomeSalaryNode, spentNode, (double)ToDollars(salarySpentShareCents)));
        edges.Add(new SankeyEdge<double>(incomeSalaryNode, unspentNode, (double)ToDollars(salaryUnspentShareCents)));

        AddSplitEdges(edges, incomeOtherNode, otherIncomeCents, totalIncomeCents, flowSpentCents, flowUnspentCents, spentNode, unspentNode);

        foreach (var (parent, parentAmountCents) in parentTotalsCents)
        {
            var forceUncategorizedNode = string.Equals(parent, UncategorizedBucket, StringComparison.OrdinalIgnoreCase);
            if (parentAmountCents <= 0 && !forceUncategorizedNode)
                continue;

            var parentDisplay = parentDisplayNames.GetValueOrDefault(parent, parent);
            var parentNode = NodeWithAmount(parentDisplay, parentAmountCents);

            edges.Add(new SankeyEdge<double>(spentNode, parentNode, (double)ToDollars(parentAmountCents)));

            if (!childTotalsByParentCents.TryGetValue(parent, out var childTotalsCents))
                continue;

            var childDisplay = childDisplayByParent.GetValueOrDefault(parent);
            foreach (var (childKey, childAmountCents) in childTotalsCents)
            {
                if (childAmountCents <= 0)
                    continue;

                var childName = childDisplay?.GetValueOrDefault(childKey, childKey) ?? childKey;
                var childNode = NodeWithAmount(childName, childAmountCents);

                // Avoid self-loop artifacts when parent and child collapse to same node label/value.
                if (string.Equals(parentNode, childNode, StringComparison.Ordinal))
                    continue;

                edges.Add(new SankeyEdge<double>(parentNode, childNode, (double)ToDollars(childAmountCents)));
            }
        }

        return edges;
    }

    private static void AddSplitEdges(
        List<SankeyEdge<double>> edges,
        string source,
        long sourceIncomeCents,
        long totalIncomeCents,
        long flowSpentCents,
        long flowUnspentCents,
        string spentNode,
        string unspentNode)
    {
        if (sourceIncomeCents <= 0 || totalIncomeCents <= 0)
            return;

        var spentShareCents = ProportionalShare(flowSpentCents, sourceIncomeCents, totalIncomeCents);
        var unspentShareCents = ProportionalShare(flowUnspentCents, sourceIncomeCents, totalIncomeCents);

        if (spentShareCents > 0)
            edges.Add(new SankeyEdge<double>(source, spentNode, (double)ToDollars(spentShareCents)));

        if (unspentShareCents > 0)
            edges.Add(new SankeyEdge<double>(source, unspentNode, (double)ToDollars(unspentShareCents)));
    }

    private bool TryResolveCategoryPath(TransactionResource transaction, out CategoryPath categoryPath)
    {
        var categoryId = transaction.Relationships?.Category?.Data?.Id;

        if (string.IsNullOrWhiteSpace(categoryId) || !_categoriesById.TryGetValue(categoryId, out var category))
        {
            categoryPath = default!;
            return false;
        }

        var childName = _categoryNamesById.GetValueOrDefault(categoryId, category.Attributes.Name);
        var parentId = transaction.Relationships?.ParentCategory?.Data?.Id;
        if (!string.IsNullOrWhiteSpace(parentId)
            && _categoriesById.TryGetValue(parentId, out var parentCategory))
        {
            var parentName = _categoryNamesById.GetValueOrDefault(parentId, parentCategory.Attributes.Name);
            categoryPath = new CategoryPath(parentId, parentName, categoryId, childName);
            return true;
        }

        if (category.Relationships?.Parent?.Data is { } categoryParent && _categoriesById.TryGetValue(categoryParent.Id, out var categoryParentResource))
        {
            var parentName = _categoryNamesById.GetValueOrDefault(categoryParent.Id, categoryParentResource.Attributes.Name);
            categoryPath = new CategoryPath(categoryParent.Id, parentName, categoryId, childName);
            return true;
        }

        categoryPath = new CategoryPath(categoryId, childName, categoryId, childName);
        return true;
    }

    private bool HasResolvableCategory(TransactionResource transaction)
    {
        var categoryId = transaction.Relationships?.Category?.Data?.Id;
        return !string.IsNullOrWhiteSpace(categoryId) && _categoriesById.ContainsKey(categoryId);
    }

    private static Dictionary<string, long> ScaleParentTotals(
        IReadOnlyDictionary<string, long> totalsCents,
        long targetTotalCents)
    {
        if (totalsCents.Count == 0 || targetTotalCents <= 0)
            return totalsCents.Keys.ToDictionary(k => k, _ => 0L, StringComparer.OrdinalIgnoreCase);

        var currentTotal = totalsCents.Values.Sum();
        if (currentTotal <= 0)
            return totalsCents.Keys.ToDictionary(k => k, _ => 0L, StringComparer.OrdinalIgnoreCase);

        var scaled = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        var remainders = new List<(string Key, decimal Remainder)>();
        long assigned = 0;

        foreach (var (key, value) in totalsCents)
        {
            var exact = (decimal)value * targetTotalCents / currentTotal;
            var floor = (long)Math.Floor(exact);
            scaled[key] = floor;
            assigned += floor;
            remainders.Add((key, exact - floor));
        }

        var remainderCents = targetTotalCents - assigned;
        foreach (var (key, _) in remainders.OrderByDescending(r => r.Remainder).ThenBy(r => r.Key, StringComparer.OrdinalIgnoreCase))
        {
            if (remainderCents <= 0)
                break;
            scaled[key] += 1;
            remainderCents--;
        }

        return scaled;
    }

    private static Dictionary<string, Dictionary<string, long>> ScaleChildTotals(
        IReadOnlyDictionary<string, Dictionary<string, long>> totalsByParentCents,
        IReadOnlyDictionary<string, long> scaledParentTotalsCents)
    {
        var result = new Dictionary<string, Dictionary<string, long>>(StringComparer.OrdinalIgnoreCase);
        foreach (var (parentKey, childTotalsCents) in totalsByParentCents)
        {
            var scaledParent = scaledParentTotalsCents.GetValueOrDefault(parentKey);
            result[parentKey] = ScaleParentTotals(childTotalsCents, scaledParent);
        }
        return result;
    }

    private static void EnsureBucketVisibleAfterScaling(
        string bucketKey,
        Dictionary<string, long> scaledParentTotalsCents,
        Dictionary<string, Dictionary<string, long>> scaledChildTotalsByParentCents)
    {
        if (!scaledParentTotalsCents.TryGetValue(bucketKey, out var bucketValue) || bucketValue > 0)
            return;

        if (scaledParentTotalsCents.Values.Sum() <= 0)
            return;

        var donor = scaledParentTotalsCents
            .Where(kvp => !string.Equals(kvp.Key, bucketKey, StringComparison.OrdinalIgnoreCase) && kvp.Value > 1)
            .OrderByDescending(kvp => kvp.Value)
            .Select(kvp => kvp.Key)
            .FirstOrDefault();

        if (donor is null)
            return;

        scaledParentTotalsCents[donor] -= 1;
        scaledParentTotalsCents[bucketKey] = 1;

        if (!scaledChildTotalsByParentCents.TryGetValue(bucketKey, out var bucketChildren))
        {
            bucketChildren = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
            scaledChildTotalsByParentCents[bucketKey] = bucketChildren;
        }
        bucketChildren[UncategorizedBucket] = 1;

        if (scaledChildTotalsByParentCents.TryGetValue(donor, out var donorChildren))
        {
            var donorChild = donorChildren
                .Where(kvp => kvp.Value > 1)
                .OrderByDescending(kvp => kvp.Value)
                .Select(kvp => kvp.Key)
                .FirstOrDefault();

            if (donorChild is not null)
                donorChildren[donorChild] -= 1;
        }
    }

    private static long ProportionalShare(long targetTotalCents, long sourcePartCents, long sourceTotalCents)
        => sourceTotalCents <= 0 ? 0 : (long)Math.Round((decimal)targetTotalCents * sourcePartCents / sourceTotalCents, MidpointRounding.AwayFromZero);

    private static string NodeWithAmount(string label, long cents) => $"{label} ({ToDollars(cents):C2})";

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

    private sealed record SalaryPeriodInsights(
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

    private sealed record CategoryPath(string ParentKey, string ParentDisplay, string ChildKey, string ChildDisplay);
}
