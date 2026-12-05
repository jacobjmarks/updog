using MudBlazor;
using MudBlazor.Charts;
using Updog.Core;
using Updog.Core.Insights;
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
            var now = DateTimeOffset.Now;
            var (since, until) = InsightsTimeframe.ResolveWindow(_preset, now);

            var accounts = (await AppState.DataSource.GetAccountsAsync(ct)).ToList();
            var homeLoanAccountId = AppState.HomeLoanAccountId;
            var currentTotalCents = TotalBalanceInsightsCalculator.CurrentTotalCents(accounts, homeLoanAccountId);

            // Fetched through to now (not `until`): reconstructing the balance at any point in the
            // past means walking backwards from the current known balance, so every transaction
            // between the window and today is needed even when the window itself ends earlier.
            var transactions = (await AppState.DataSource.GetTransactionsAsync(since: since, ct: ct)).ToList();

            var insights = TotalBalanceInsightsCalculator.Calculate(
                transactions, currentTotalCents, homeLoanAccountId, since, until, now, ct);
            _inOut = insights.InOut;

            _balanceChartSeries =
            [
                new ChartSeries<double>
                {
                    Name = "Balance",
                    Data = insights.Balance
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

    private static string FormatCurrency(decimal amount) => amount.ToString("C");
}
