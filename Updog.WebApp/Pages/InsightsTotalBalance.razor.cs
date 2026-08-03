using MudBlazor;
using MudBlazor.Charts;
using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public partial class InsightsTotalBalance
{
    private bool _loading = true;
    private InsightsTimeframePreset _preset = InsightsTimeframePreset.Last6Months;

    private InOutSummary? _inOut;
    private List<ChartSeries<double>> _balanceChartSeries = [];
    private readonly TimeSeriesChartOptions _balanceChartOptions = new() { YAxisFormat = "C0", ShowLegend = false };

    protected override Task OnAuthenticatedInitializedAsync(CancellationToken ct) => LoadAsync(ct);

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

    private async Task LoadAsync(CancellationToken ct)
    {
        _loading = true;
        try
        {
            var up = AppState.UpBankApiClient;
            var (since, until) = InsightsTimeframe.ResolveWindow(_preset);

            var accounts = new List<AccountResource>();
            await foreach (var account in up.GetAllAccountsAsync(ct: ct))
            {
                ct.ThrowIfCancellationRequested();
                accounts.Add(account);
            }
            ct.ThrowIfCancellationRequested();
            var homeLoanAccountId = accounts.Find(a => a.Attributes.AccountType == "HOME_LOAN")?.Id;
            var relevantAccounts = accounts.Where(a => a.Id != homeLoanAccountId).ToList();

            var currentTotalCents = relevantAccounts.Sum(a => (long)a.Attributes.Balance.ValueInBaseUnits);

            // Fetched through to now (not `until`): reconstructing the balance at any point in the
            // past means walking backwards from the current known balance, so every transaction
            // between the window and today is needed even when the window itself ends earlier.
            var transactions = new List<TransactionResource>();
            var source = since.HasValue
                ? up.GetAllTransactionsAsync(since.Value, ct: ct)
                : up.GetAllTransactionsAsync(ct: ct);
            await foreach (var transaction in source)
            {
                ct.ThrowIfCancellationRequested();
                transactions.Add(transaction);
            }
            ct.ThrowIfCancellationRequested();

            var relevantTransactions = transactions.Where(t => !t.IsInternal(homeLoanAccountId)).ToList();

            var today = DateOnly.FromDateTime(DateTime.Now);
            var startDay = since.HasValue
                ? DateOnly.FromDateTime(since.Value.LocalDateTime)
                : EarliestDay(relevantTransactions, today);
            var windowEndDay = until.HasValue ? DateOnly.FromDateTime(until.Value.LocalDateTime) : today;
            bool InWindow(DateOnly day) => day >= startDay && day <= windowEndDay;

            // Unlike the balance series below, In/Out totals must only reflect the selected window,
            // not the extra tail of transactions fetched solely to anchor the backward balance walk.
            var windowedTransactions = relevantTransactions.Where(t => InWindow(TransactionDay(t)));
            _inOut = ComputeInOut(windowedTransactions);

            var series = ComputeBalanceSeries(relevantTransactions, currentTotalCents, startDay, today, ct);
            var points = series.Where(p => InWindow(p.Day)).ToList();

            _balanceChartSeries =
            [
                new ChartSeries<double>
                {
                    Name = "Balance",
                    Data = points
                        .Select(p => new TimeValue<double>(p.Day.ToDateTime(TimeOnly.MinValue), decimal.ToDouble(p.Balance)))
                        .ToList(),
                    TooltipYValueFormat = "C",
                }
            ];

            _balanceChartOptions.TimeLabelSpacing = TimeSpan.FromDays(30);
            _balanceChartOptions.TimeLabelSpacingRounding = true;
            _balanceChartOptions.TimeLabelFormat = "MMM \\'yy";
            _balanceChartOptions.TooltipTimeLabelFormat = "MMM d, yyyy";
        }
        finally
        {
            _loading = false;
        }
    }

    private static DateOnly EarliestDay(IReadOnlyList<TransactionResource> transactions, DateOnly fallback) =>
        transactions.Count == 0 ? fallback : transactions.Min(TransactionDay);

    private static DateOnly TransactionDay(TransactionResource t) =>
        DateOnly.FromDateTime(t.Attributes.CreatedAt.LocalDateTime);

    private static string FormatCurrency(decimal amount) => amount.ToString("C");

    /// <summary>
    /// Totals external money in, out, and net over the (optional) date window.
    /// <paramref name="excludedAccountId"/> is an account that's out of scope for the caller (e.g.
    /// the Home Loan account when its toggle is off): transfers whose counterpart is that account
    /// are treated as external, since that money has actually left the scoped balance.
    /// </summary>
    public static InOutSummary ComputeInOut(IEnumerable<TransactionResource> transactions)
    {
        var inCents = transactions
            .Where(t => t.Attributes.Amount.ValueInBaseUnits > 0)
            .Sum(t => (long)t.Attributes.Amount.ValueInBaseUnits);
        var outCents = transactions
            .Where(t => t.Attributes.Amount.ValueInBaseUnits < 0)
            .Sum(t => (long)Math.Abs(t.Attributes.Amount.ValueInBaseUnits));

        var inCount = transactions.Count(t => t.Attributes.Amount.ValueInBaseUnits > 0);
        var outCount = transactions.Count(t => t.Attributes.Amount.ValueInBaseUnits < 0);

        return new InOutSummary(inCents / 100m, outCents / 100m, (inCents - outCents) / 100m, inCount, outCount);
    }

    /// <summary>
    /// Reconstructs the end-of-day total balance for every day in [<paramref name="startDay"/>,
    /// <paramref name="anchorDay"/>], working backwards from the known current balance. The current
    /// balance (<paramref name="currentTotalCents"/>) is taken to be the balance at the end of
    /// <paramref name="anchorDay"/>; each earlier day's balance is that day-after's balance minus
    /// the day-after's transactions.
    ///
    /// <paramref name="scopedTransactions"/> must be exactly the transactions belonging to the
    /// accounts whose balances make up <paramref name="currentTotalCents"/>. No type filtering is
    /// applied here: every transaction is a real balance movement (both legs of an internal transfer
    /// are present in the full history, so they net out at the total level).
    /// </summary>
    public static IReadOnlyList<BalancePoint> ComputeBalanceSeries(
        IEnumerable<TransactionResource> scopedTransactions, long currentTotalCents, DateOnly startDay, DateOnly anchorDay, CancellationToken ct = default)
    {
        if (anchorDay < startDay)
            return [];

        var centsByDay = scopedTransactions
            .GroupBy(t => DateOnly.FromDateTime(t.Attributes.CreatedAt.DateTime))
            .ToDictionary(g => g.Key, g => g.Sum(t => (long)t.Attributes.Amount.ValueInBaseUnits));

        var descending = new List<BalancePoint>();
        var running = currentTotalCents;
        for (var day = anchorDay; day >= startDay; day = day.AddDays(-1))
        {
            ct.ThrowIfCancellationRequested();
            descending.Add(new BalancePoint(day, running / 100m));

            // Step back one day: removing this day's movements yields the previous day's closing balance.
            if (centsByDay.TryGetValue(day, out var cents))
                running -= cents;
        }

        descending.Reverse();
        return descending;
    }

    /// <summary>Totals of external money in vs out over a period. Amounts are in dollars.</summary>
    public sealed record InOutSummary(decimal TotalIn, decimal TotalOut, decimal Net, int InCount, int OutCount);

    /// <summary>Total balance at the end of a given day. Amount is in dollars.</summary>
    public sealed record BalancePoint(DateOnly Day, decimal Balance);

    /// <summary>Total money spent (outgoing) in a given calendar month. Amount is in dollars.</summary>
    public sealed record MonthlySpend(DateOnly Month, decimal Total);
}
