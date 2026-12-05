using Updog.Core.Models;

namespace Updog.Core.Insights;

/// <summary>Pure filtering, bucketing and monthly-total calculations behind the Spending insights page.</summary>
public static class SpendingInsightsCalculator
{
    /// <summary>Filter value meaning "no filtering".</summary>
    public const string AllValue = "";
    public const string UncategorizedValue = "__uncategorized__";
    public const string UntaggedValue = "__untagged__";

    public const string GoodLifeBucket = "good life";
    public const string PersonalBucket = "personal";
    public const string HomeBucket = "home";
    public const string TransportBucket = "transport";
    public const string UncategorizedBucket = "uncategorized";

    /// <summary>The current month is included by default once this many days or fewer remain in it.</summary>
    public const int NearMonthEndDays = 10;

    public static IReadOnlyList<SpendingBucketDefinition> Buckets { get; } =
    [
        new(GoodLifeBucket, "Good life", "#f8db42"),
        new(PersonalBucket, "Personal", "#fd8839"),
        new(HomeBucket, "Home", "#c775bf"),
        new(TransportBucket, "Transport", "#5792cc"),
        new(UncategorizedBucket, "Uncategorized", "#fafafa"),
    ];

    /// <summary>Accounts spending can be viewed for: everything except home loans, transactional accounts first.</summary>
    public static List<AccountResource> SelectableAccounts(IEnumerable<AccountResource> accounts) =>
        [.. accounts
            .Where(a => !a.IsHomeLoan())
            .OrderBy(a => a.Attributes.AccountType == AccountTypes.Transactional ? 0 : 1)];

    /// <summary>Account selection meaning every transactional account together (e.g. Spending + 2Up Spending).</summary>
    public const string AllTransactionalValue = "__all_transactional__";

    public static List<AccountResource> TransactionalAccounts(IEnumerable<AccountResource> accounts) =>
        [.. accounts.Where(a => a.Attributes.AccountType == AccountTypes.Transactional)];

    /// <summary>The combined option is only offered when there is more than one transactional account.</summary>
    public static bool HasAllTransactionalOption(IEnumerable<AccountResource> selectableAccounts) =>
        TransactionalAccounts(selectableAccounts).Count > 1;

    /// <summary>The user's own (individual) transactional account, else any transactional account, else the first
    /// selectable account; null when there are none.</summary>
    public static AccountResource? DefaultAccount(IReadOnlyList<AccountResource> selectableAccounts) =>
        selectableAccounts.FirstOrDefault(a =>
            a.Attributes.AccountType == AccountTypes.Transactional && a.Attributes.OwnershipType == AccountOwnershipTypes.Individual)
        ?? selectableAccounts.FirstOrDefault();

    /// <summary>The initial selection: every transactional account together when there are several, otherwise
    /// <see cref="DefaultAccount"/>'s id. Null when there are no selectable accounts.</summary>
    public static string? DefaultSelection(IReadOnlyList<AccountResource> selectableAccounts) =>
        HasAllTransactionalOption(selectableAccounts)
            ? AllTransactionalValue
            : DefaultAccount(selectableAccounts)?.Id;

    /// <summary>Drops transactions that aren't spend from the perspective of <paramref name="account"/>.
    /// For savers, money leaving to anywhere but another saver counts as spend (it is a transfer or cover to a
    /// transactional account, which is how saver money actually gets spent), so
    /// <see cref="TransactionResourceExtensions.IsInternal"/> would wrongly drop it. Every other account type
    /// uses <see cref="TransactionResourceExtensions.IsInternal"/>.</summary>
    public static List<TransactionResource> Spendable(
        IEnumerable<TransactionResource> transactions, AccountResource account, IReadOnlyCollection<AccountResource> allAccounts)
    {
        if (!account.IsSaver())
        {
            var homeLoanAccountId = allAccounts.FindHomeLoanAccountId();
            return [.. transactions.Where(t => !t.IsInternal(homeLoanAccountId))];
        }

        var saverIds = allAccounts.Where(a => a.IsSaver()).Select(a => a.Id).ToHashSet(StringComparer.Ordinal);
        return [.. transactions.Where(t => !IsInternalToSaver(t, saverIds))];
    }

    // Transfers to closed savers carry no transfer account, so they can't be told apart from outflows to a transactional account.
    private static bool IsInternalToSaver(TransactionResource transaction, HashSet<string> saverIds)
    {
        var type = transaction.Attributes.TransactionType;
        if (type is TransactionTypes.Interest or TransactionTypes.RoundUp)
            return true;

        var transferAccountId = transaction.Relationships?.TransferAccount?.Data?.Id;
        return transferAccountId is not null && saverIds.Contains(transferAccountId);
    }

    /// <summary>Distinct tag ids, case-insensitively ordered.</summary>
    public static List<string> TagIds(IEnumerable<TransactionResource> transactions) =>
        transactions
            .SelectMany(t => t.Relationships?.Tags?.Data ?? [])
            .Select(t => t.Id)
            .Distinct()
            .OrderBy(t => t, StringComparer.OrdinalIgnoreCase)
            .ToList();

    /// <summary>Top-level categories first, each immediately followed by its children, all in source order.
    /// Categories whose parent is missing from <paramref name="categories"/> are treated as roots.</summary>
    public static List<CategoryResource> OrderCategories(IReadOnlyList<CategoryResource> categories, CancellationToken ct = default)
    {
        var categoriesById = categories.ToDictionary(c => c.Id);
        var childrenByParent = categories
            .Where(c => c.Relationships?.Parent?.Data != null)
            .ToLookup(c => c.Relationships!.Parent!.Data!.Id);

        var parents = categories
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
        foreach (var category in categories)
            AddSubtree(category);

        return ordered;
    }

    /// <summary>Whether the current month should be included by default: true once the month is within
    /// <see cref="NearMonthEndDays"/> of ending, when it is close to complete.</summary>
    public static bool IncludeCurrentMonthByDefault(DateTimeOffset now)
    {
        var local = now.LocalDateTime;
        var daysRemaining = DateTime.DaysInMonth(local.Year, local.Month) - local.Day;
        return daysRemaining <= NearMonthEndDays;
    }

    /// <summary>Applies the category/tag filters to <paramref name="spendable"/> and totals the outgoing
    /// transactions per bucket per month. A null <paramref name="since"/> starts at the earliest filtered
    /// transaction's month (or the current month); a null <paramref name="until"/> ends at the current month.
    /// When <paramref name="includeCurrentMonth"/> is false, the current month's transactions and month are dropped.</summary>
    public static SpendingInsights Calculate(
        IEnumerable<TransactionResource> spendable,
        IReadOnlyDictionary<string, CategoryResource> categoriesById,
        string categoryFilter,
        string tagFilter,
        DateTimeOffset? since,
        DateTimeOffset? until,
        DateTimeOffset now,
        bool includeCurrentMonth = true)
    {
        var today = DateOnly.FromDateTime(now.LocalDateTime);
        var currentMonth = new DateOnly(today.Year, today.Month, 1);

        var transactions = ApplyFilters(spendable, categoryFilter, tagFilter)
            .Where(t => t.Attributes.Amount.ValueInBaseUnits < 0)
            .Where(t => includeCurrentMonth || MonthStart(t) != currentMonth)
            .OrderByDescending(t => t.Attributes.CreatedAt)
            .ToList();

        var startMonth = since.HasValue
            ? new DateOnly(since.Value.Year, since.Value.Month, 1)
            : EarliestMonth(transactions, currentMonth);
        var endMonth = until.HasValue
            ? new DateOnly(until.Value.Year, until.Value.Month, 1)
            : currentMonth;
        if (!includeCurrentMonth && endMonth >= currentMonth)
            endMonth = currentMonth.AddMonths(-1);

        var months = MonthsInRange(startMonth, endMonth);
        var monthIndex = months
            .Select((month, index) => (month, index))
            .ToDictionary(x => x.month, x => x.index);

        var totals = Buckets.ToDictionary(b => b.Key, _ => new decimal[months.Count]);
        var totalSpent = 0m;

        foreach (var transaction in transactions)
        {
            if (!monthIndex.TryGetValue(MonthStart(transaction), out var index))
                continue;

            var amount = Math.Abs(transaction.Attributes.Amount.ValueInBaseUnits) / 100m;
            totals[ClassifyBucket(transaction, categoriesById)][index] += amount;
            totalSpent += amount;
        }

        var series = Buckets.Select(b => new SpendingBucketSeries(b, totals[b.Key])).ToList();
        var monthlyAverage = months.Count > 0 ? totalSpent / months.Count : 0m;
        return new SpendingInsights(transactions, months, series, totalSpent, monthlyAverage, totalSpent > 0m);
    }

    /// <summary>Maps the transaction's category to its top-level ancestor's bucket; anything unrecognised is
    /// <see cref="UncategorizedBucket"/>.</summary>
    public static string ClassifyBucket(TransactionResource transaction, IReadOnlyDictionary<string, CategoryResource> categoriesById)
    {
        var categoryId = transaction.Relationships?.Category?.Data?.Id;
        if (string.IsNullOrWhiteSpace(categoryId))
            return UncategorizedBucket;

        if (!categoriesById.TryGetValue(categoryId, out var category))
            return UncategorizedBucket;

        var top = category;
        while (top.Relationships?.Parent?.Data is { } parent && categoriesById.TryGetValue(parent.Id, out var parentCategory))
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

    private static IEnumerable<TransactionResource> ApplyFilters(
        IEnumerable<TransactionResource> transactions, string categoryFilter, string tagFilter)
    {
        transactions = categoryFilter switch
        {
            AllValue => transactions,
            UncategorizedValue => transactions.Where(t => t.Relationships?.Category?.Data == null),
            _ => transactions.Where(t =>
                t.Relationships?.Category?.Data?.Id == categoryFilter
                || t.Relationships?.ParentCategory?.Data?.Id == categoryFilter),
        };

        return tagFilter switch
        {
            AllValue => transactions,
            UntaggedValue => transactions.Where(t => t.Relationships?.Tags?.Data is not { Count: > 0 }),
            _ => transactions.Where(t => t.Relationships?.Tags?.Data.Exists(tag => tag.Id == tagFilter) == true),
        };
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

    // Local time, matching how the page has always bucketed transactions into months.
    private static DateOnly MonthStart(TransactionResource t)
    {
        var date = t.Attributes.CreatedAt.LocalDateTime;
        return new DateOnly(date.Year, date.Month, 1);
    }
}
