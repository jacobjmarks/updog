using Microsoft.AspNetCore.Components;
using MudBlazor;
using MudBlazor.Charts;
using Updog.Core;
using Updog.Core.Insights;
using Updog.Core.Models;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public partial class HomeLoan
{
    // Up Bank launched in 2018; avoids sending DateTimeOffset.MinValue as filter[since].
    private static readonly DateTimeOffset HistoryFloor = new(2018, 1, 1, 0, 0, 0, TimeSpan.Zero);

    [Inject] public NavigationManager NavigationManager { get; set; } = null!;

    private AccountResource _homeLoanAccount = null!;
    private List<TransactionResource> _homeLoanTransactions = [];
    private string _totalDrawdown = null!;
    private string _totalInterest = null!;
    private string _totalRepayments = null!;
    private bool _loading = true;

    private List<ChartSeries<double>> _balanceChartSeries = [];
    private readonly TimeSeriesChartOptions _balanceChartOptions = new()
    {
        YAxisFormat = "C",
        ShowLegend = false,
        TimeLabelSpacing = TimeSpan.FromDays(60),
        TimeLabelFormat = "MMM \\'yy",
    };
    private List<ChartSeries<double>> _interestChartSeries = [];
    private readonly TimeSeriesChartOptions _interestChartOptions = new()
    {
        YAxisFormat = "C",
        ShowLegend = false,
        TimeLabelSpacing = TimeSpan.FromDays(60),
        TimeLabelFormat = "MMM \\'yy",
    };

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        _loading = true;
        try
        {
            var accounts = await AppState.DataSource.GetAccountsAsync(ct);

            var homeLoanAccount = accounts.FindHomeLoanAccount();
            if (homeLoanAccount == null)
            {
                NavigationManager.NavigateTo("");
                return;
            }
            _homeLoanAccount = homeLoanAccount;

            _homeLoanTransactions = (await AppState.DataSource.GetTransactionsAsync(since: HistoryFloor, accountId: homeLoanAccount.Id, ct: ct)).ToList();
            _homeLoanTransactions.Reverse();

            var insights = HomeLoanInsightsCalculator.Calculate(_homeLoanTransactions);
            _totalDrawdown = insights.TotalDrawdown.ToString("C");
            _totalRepayments = insights.TotalRepayments.ToString("C");
            _totalInterest = insights.TotalInterest.ToString("C");

            ct.ThrowIfCancellationRequested();

            // Chart: Balance
            _balanceChartSeries.Add(new() { Data = ToChartData(insights.BalanceSeries) });

            // Chart: Interest
            _interestChartSeries.Add(new());
            _interestChartSeries.Add(new());
            _interestChartSeries.Add(new() { Data = ToChartData(insights.InterestSeries) });
        }
        finally
        {
            _loading = false;
        }
    }

    private static List<TimeValue<double>> ToChartData(IEnumerable<HomeLoanPoint> points) =>
        points.Select(p => new TimeValue<double>(p.Date.DateTime, decimal.ToDouble(p.Amount))).ToList();
}
