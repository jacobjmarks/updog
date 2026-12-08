using MudBlazor;
using Updog.Core;
using Updog.Core.Models;

namespace Updog.WebApp.Pages;

public partial class Accounts
{
    private bool _loading = true;
    private IReadOnlyList<AccountGroup> _groups = [];
    private IReadOnlyDictionary<string, SaverSummary> _saverSummaries = new Dictionary<string, SaverSummary>();

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        _loading = true;
        try
        {
            var accounts = await AppState.DataSource.GetAccountsAsync(ct);
            var savers = await AppState.DataSource.GetSaversAsync(ct);

            _groups = AccountGrouping.Group(accounts);
            _saverSummaries = SaverDisplay.SaversByAccountId(accounts, savers)
                .ToDictionary(pair => pair.Key, pair => SaverDisplay.Summarize(pair.Value));
        }
        finally
        {
            _loading = false;
        }
    }

    /// <summary>One muted line under the name: "2Up", the saver product when it isn't a plain saver (Maybuy, Save Up
    /// 1000, ...), and the saver's own details (goal date, installments, ...); null when there is nothing to say.</summary>
    private static string? Subtitle(AccountResource account, SaverSummary? summary)
    {
        var product = summary?.Label ?? SaverDisplay.SubtypeLabel(account.Attributes.AccountSubtype);
        // A plain saver repeats the "Savers" group title, so only other products are named.
        if (product == SaverDisplay.SubtypeLabel(SaverTypes.Saver))
            product = null;

        var parts = new List<string>();
        if (account.IsJoint())
            parts.Add("2Up");
        if (product is not null && account.KindOf() is not (AccountKind.Essentials or AccountKind.Maybuy))
            parts.Add(product);
        if (summary is not null)
            parts.AddRange(summary.Details);

        return parts.Count == 0 ? null : string.Join(" · ", parts);
    }

    private static int BarPercent(double fraction) => (int)Math.Round(Math.Clamp(fraction, 0, 1) * 100);

    private static string RailClass(AccountKind kind) => kind switch
    {
        AccountKind.Spending => "acct-rail-spending",
        AccountKind.Essentials or AccountKind.Saver or AccountKind.Maybuy => "acct-rail-saver",
        _ => "",
    };

    /// <summary>Stand-in for the emoji, which only savers (and a few named accounts) have.</summary>
    private static string KindIcon(AccountResource account) => account.KindOf() switch
    {
        AccountKind.Spending => account.IsJoint() ? Icons.Material.Filled.Group : Icons.Material.Filled.AccountBalanceWallet,
        AccountKind.Essentials => Icons.Material.Filled.Receipt,
        AccountKind.Saver => Icons.Material.Filled.Savings,
        AccountKind.Maybuy => Icons.Material.Filled.ShoppingBag,
        AccountKind.Loan => Icons.Material.Filled.Home,
        _ => Icons.Material.Filled.AccountBalance,
    };

    private static string FlagIcon(SaverFlag flag) => flag switch
    {
        SaverFlag.Locked => Icons.Material.Filled.Lock,
        SaverFlag.RoundUps => Icons.Material.Filled.Savings,
        SaverFlag.AutoTransferPaused => Icons.Material.Filled.PauseCircle,
        SaverFlag.AutoTransfer or SaverFlag.DynamicAutoTransfer or SaverFlag.ManualAutoTransfer => Icons.Material.Filled.Sync,
        _ => Icons.Material.Filled.Info,
    };

    // Groups of one repeat their only balance in the header, so only larger groups get a total.
    private static string? GroupTotal(AccountGroup group) =>
        group.Accounts.Count > 1 ? (group.TotalCents / 100m).ToString("C") : null;
}
