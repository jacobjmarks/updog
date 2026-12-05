using Updog.Core.Models;

namespace Updog.Core.Insights;

/// <summary>Pure salary-period calculations behind the Salary insights page.</summary>
public static class SalaryInsightsCalculator
{
    public const int MaxPeriodsToLoad = 3;

    private const string UncategorizedBucket = "uncategorized";
    private const string IncomeSalaryNode = "Income (Salary)";
    private const string IncomeOtherNode = "Income (Other)";
    private const string SpentNode = "Spent";
    private const string UnspentNode = "Unspent";
    private const string UncategorizedDisplay = "Uncategorized";

    private const char ZeroWidthSpace = '\u200B';

    private sealed record CategoryPath(string ParentKey, string ParentDisplay, string ChildKey, string ChildDisplay);

    private readonly record struct FlowNode(string Key, string Label);

    private readonly record struct KeyedEdge(FlowNode Source, FlowNode Target, long Cents);

    /// <summary>Builds up to <see cref="MaxPeriodsToLoad"/> salary periods, newest first. Empty when there is no
    /// positive Salary transaction. Internal transactions (see <see cref="TransactionResourceExtensions.IsInternal"/>)
    /// are ignored.</summary>
    public static IReadOnlyList<SalaryPeriodInsights> Calculate(
        IEnumerable<TransactionResource> transactions,
        IReadOnlyDictionary<string, CategoryResource> categoriesById,
        string? homeLoanAccountId,
        bool includeOtherIncome,
        DateTimeOffset now)
    {
        var candidates = transactions.Where(t => !t.IsInternal(homeLoanAccountId)).ToList();

        var salaryMatches = candidates
            .Where(t => t.Attributes.Amount.ValueInBaseUnits > 0 && IsSalary(t))
            .Select(t => t.Attributes.CreatedAt)
            .Distinct() // salary payments at the same instant open one period, not an empty one
            .OrderByDescending(createdAt => createdAt)
            .ToList();

        var requestedCount = Math.Min(MaxPeriodsToLoad, salaryMatches.Count);
        var periods = new List<SalaryPeriodInsights>(requestedCount);

        for (var i = 0; i < requestedCount; i++)
        {
            var start = salaryMatches[i];
            var endExclusive = i == 0 ? now : salaryMatches[i - 1];

            var periodTransactions = candidates
                .Where(t => t.Attributes.CreatedAt >= start && t.Attributes.CreatedAt < endExclusive)
                .ToList();

            periods.Add(BuildPeriodInsights(i + 1, start, endExclusive, periodTransactions, categoriesById, includeOtherIncome));
        }

        return periods;
    }

    private static bool IsSalary(TransactionResource transaction) =>
        string.Equals(transaction.Attributes.TransactionType, TransactionTypes.Salary, StringComparison.OrdinalIgnoreCase);

    private static SalaryPeriodInsights BuildPeriodInsights(
        int periodNumber,
        DateTimeOffset start,
        DateTimeOffset endExclusive,
        IReadOnlyList<TransactionResource> periodTransactions,
        IReadOnlyDictionary<string, CategoryResource> categoriesById,
        bool includeOtherIncome)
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
                if (IsSalary(transaction))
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
            if (!TryResolveCategoryPath(transaction, categoriesById, out var categoryPath))
            {
                uncategorizedSpentCents += amountCents;
                continue;
            }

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

        var includedOtherIncomeCents = includeOtherIncome ? otherIncomeRawCents : 0L;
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

        return new SalaryPeriodInsights(
            periodNumber,
            start,
            endExclusive,
            salaryIncomeCents,
            otherIncomeRawCents,
            includedOtherIncomeCents,
            totalSpentCents,
            remainingCents,
            edges);
    }

    private static List<SalaryFlowEdge> BuildEdges(
        long salaryIncomeCents,
        long otherIncomeCents,
        long flowSpentCents,
        long flowUnspentCents,
        IReadOnlyDictionary<string, long> parentTotalsCents,
        IReadOnlyDictionary<string, string> parentDisplayNames,
        IReadOnlyDictionary<string, Dictionary<string, long>> childTotalsByParentCents,
        IReadOnlyDictionary<string, Dictionary<string, string>> childDisplayByParent)
    {
        var edges = new List<KeyedEdge>();

        var incomeSalaryNode = new FlowNode("income:salary", NodeWithAmount(IncomeSalaryNode, salaryIncomeCents));
        var incomeOtherNode = new FlowNode("income:other", NodeWithAmount(IncomeOtherNode, otherIncomeCents));
        var spentNode = new FlowNode("spent", NodeWithAmount(SpentNode, flowSpentCents));
        var unspentNode = new FlowNode("unspent", NodeWithAmount(UnspentNode, flowUnspentCents));

        var spentShares = AllocateByLargestRemainder(flowSpentCents, salaryIncomeCents, otherIncomeCents);
        var unspentShares = AllocateByLargestRemainder(flowUnspentCents, salaryIncomeCents, otherIncomeCents);

        // Always materialize these core nodes even when values are zero.
        edges.Add(new KeyedEdge(incomeSalaryNode, spentNode, spentShares[0]));
        edges.Add(new KeyedEdge(incomeSalaryNode, unspentNode, unspentShares[0]));

        if (otherIncomeCents > 0)
        {
            if (spentShares[1] > 0)
                edges.Add(new KeyedEdge(incomeOtherNode, spentNode, spentShares[1]));

            if (unspentShares[1] > 0)
                edges.Add(new KeyedEdge(incomeOtherNode, unspentNode, unspentShares[1]));
        }

        foreach (var (parent, parentAmountCents) in parentTotalsCents)
        {
            var forceUncategorizedNode = string.Equals(parent, UncategorizedBucket, StringComparison.OrdinalIgnoreCase);
            if (parentAmountCents <= 0 && !forceUncategorizedNode)
                continue;

            var parentDisplay = parentDisplayNames.GetValueOrDefault(parent, parent);
            var parentNode = new FlowNode($"category:{parent}", NodeWithAmount(parentDisplay, parentAmountCents));

            edges.Add(new KeyedEdge(spentNode, parentNode, parentAmountCents));

            if (!childTotalsByParentCents.TryGetValue(parent, out var childTotalsCents))
                continue;

            var childDisplay = childDisplayByParent.GetValueOrDefault(parent);
            foreach (var (childKey, childAmountCents) in childTotalsCents)
            {
                if (childAmountCents <= 0)
                    continue;

                // Avoid self-loop artifacts when a category is its own parent.
                if (string.Equals(parent, childKey, StringComparison.OrdinalIgnoreCase))
                    continue;

                var childName = childDisplay?.GetValueOrDefault(childKey, childKey) ?? childKey;
                var childNode = new FlowNode($"category:{parent}/{childKey}", NodeWithAmount(childName, childAmountCents));

                edges.Add(new KeyedEdge(parentNode, childNode, childAmountCents));
            }
        }

        return ToDisplayEdges(edges);
    }

    /// <summary>Splits <paramref name="totalCents"/> across <paramref name="weights"/> so the shares sum exactly
    /// to the total (largest remainder; the earlier weight wins ties). All zeros when there is nothing to split.</summary>
    private static long[] AllocateByLargestRemainder(long totalCents, params long[] weights)
    {
        var shares = new long[weights.Length];
        var weightSum = weights.Sum();
        if (totalCents <= 0 || weightSum <= 0)
            return shares;

        var remainders = new decimal[weights.Length];
        long assigned = 0;
        for (var i = 0; i < weights.Length; i++)
        {
            var exact = (decimal)totalCents * weights[i] / weightSum;
            shares[i] = (long)Math.Floor(exact);
            remainders[i] = exact - shares[i];
            assigned += shares[i];
        }

        foreach (var i in Enumerable.Range(0, weights.Length).OrderByDescending(i => remainders[i]).Take((int)(totalCents - assigned)))
            shares[i]++;

        return shares;
    }

    /// <summary>Gives each node key one display name. Labels embed the amount, so distinct nodes can share a label;
    /// the chart identifies nodes by name, so later ones get invisible zero-width spaces to stay separate.</summary>
    private static List<SalaryFlowEdge> ToDisplayEdges(List<KeyedEdge> edges)
    {
        var namesByKey = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var usedNames = new HashSet<string>(StringComparer.Ordinal);

        string NameOf(FlowNode node)
        {
            if (namesByKey.TryGetValue(node.Key, out var name))
                return name;

            var padding = 0;
            name = node.Label;
            while (!usedNames.Add(name))
                name = node.Label + new string(ZeroWidthSpace, ++padding);

            namesByKey[node.Key] = name;
            return name;
        }

        return [.. edges.Select(e => new SalaryFlowEdge(NameOf(e.Source), NameOf(e.Target), e.Cents))];
    }

    private static bool TryResolveCategoryPath(
        TransactionResource transaction,
        IReadOnlyDictionary<string, CategoryResource> categoriesById,
        out CategoryPath categoryPath)
    {
        var categoryId = transaction.Relationships?.Category?.Data?.Id;

        if (string.IsNullOrWhiteSpace(categoryId) || !categoriesById.TryGetValue(categoryId, out var category))
        {
            categoryPath = default!;
            return false;
        }

        var childName = category.Attributes.Name;
        var parentId = transaction.Relationships?.ParentCategory?.Data?.Id;
        if (!string.IsNullOrWhiteSpace(parentId)
            && categoriesById.TryGetValue(parentId, out var parentCategory))
        {
            categoryPath = new CategoryPath(parentId, parentCategory.Attributes.Name, categoryId, childName);
            return true;
        }

        if (category.Relationships?.Parent?.Data is { } categoryParent && categoriesById.TryGetValue(categoryParent.Id, out var categoryParentResource))
        {
            categoryPath = new CategoryPath(categoryParent.Id, categoryParentResource.Attributes.Name, categoryId, childName);
            return true;
        }

        categoryPath = new CategoryPath(categoryId, childName, categoryId, childName);
        return true;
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

    // Labels use current-culture currency formatting (en-AU in the app).
    private static string NodeWithAmount(string label, long cents) => $"{label} ({cents / 100m:C2})";
}
