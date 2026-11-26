using Microsoft.AspNetCore.Components;
using MudBlazor;
using MudBlazor.Charts;
using Updog.Core;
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

            var totalDrawdown = _homeLoanTransactions
                .Where(t => t.Attributes.Amount.ValueInBaseUnits < 0
                    && t.Attributes.TransactionType != "Interest")
                .Sum(t => t.Attributes.Amount.ValueInBaseUnits) / 100m;
            _totalDrawdown = totalDrawdown.ToString("C");

            var totalRepayments = _homeLoanTransactions
                .Where(t => t.Attributes.Amount.ValueInBaseUnits > 0)
                .Sum(t => t.Attributes.Amount.ValueInBaseUnits) / 100m;
            _totalRepayments = totalRepayments.ToString("C");

            var totalInterest = _homeLoanTransactions
                .Where(t => t.Attributes.TransactionType == "Interest")
                .Sum(t => t.Attributes.Amount.ValueInBaseUnits) / 100m;
            _totalInterest = totalInterest.ToString("C");

            ct.ThrowIfCancellationRequested();

            // Chart: Balance
            _balanceChartSeries.Add(new()
            {
                Data = _homeLoanTransactions
                    // .OrderBy(t => t.Attributes.SettledAt ?? t.Attributes.CreatedAt)
                    .Aggregate(new List<(DateTimeOffset Date, decimal Value)>(), (results, t) =>
                    {
                        var date = t.Attributes.SettledAt ?? t.Attributes.CreatedAt;

                        if (t.Attributes.TransactionType == "Drawdown"
                        || t.Attributes.TransactionType == "Lenders Mortgage Insurance")
                        {
                            if (results.Count == 0)
                                results.Add(new(date, -t.Attributes.Amount.ValueInBaseUnits));
                            else
                                results[0] = new(date, results[0].Value + -t.Attributes.Amount.ValueInBaseUnits);
                        }
                        else
                        {
                            var value = results.Count == 0
                                ? -t.Attributes.Amount.ValueInBaseUnits
                                : results[results.Count - 1].Value + -t.Attributes.Amount.ValueInBaseUnits;
                            results.Add((date, value));
                        }

                        return results;
                    })
                    .Select(d => new TimeValue<double>(d.Date.DateTime, decimal.ToDouble(d.Value / 100m)))
                    .ToList(),
            });

            // Chart: Interest
            _interestChartSeries.Add(new());
            _interestChartSeries.Add(new());
            _interestChartSeries.Add(new()
            {
                Data = _homeLoanTransactions
                    .Where(t => t.Attributes.TransactionType == "Interest")
                    // .OrderBy(t => t.Attributes.SettledAt ?? t.Attributes.CreatedAt)
                    .Aggregate(new List<(DateTimeOffset Date, decimal Value)>(), (results, t) =>
                    {
                        var date = t.Attributes.SettledAt ?? t.Attributes.CreatedAt;
                        var value = -t.Attributes.Amount.ValueInBaseUnits;
                        results.Add((date, value));
                        return results;
                    })
                    .Select(d => new TimeValue<double>(d.Date.DateTime, decimal.ToDouble(d.Value / 100m)))
                    .ToList(),
            });
        }
        finally
        {
            _loading = false;
        }
    }
}
