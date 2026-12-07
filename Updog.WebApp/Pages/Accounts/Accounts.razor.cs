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

    /// <summary>"2Up" for joint accounts, then the saver product (e.g. "2Up · Maybuy"); null when neither applies.</summary>
    private string? Subtitle(AccountResource account)
    {
        var product = _saverSummaries.TryGetValue(account.Id, out var summary)
            ? summary.Label
            : SaverDisplay.SubtypeLabel(account.Attributes.AccountSubtype);
        // A plain saver repeats the "Savers" group title, so only other products are named.
        if (product == SaverDisplay.SubtypeLabel(SaverTypes.Saver))
            product = null;

        var parts = new[] { account.IsJoint() ? "2Up" : null, product }.Where(part => part is not null);
        var text = string.Join(" · ", parts);

        return text.Length == 0 ? null : text;
    }

    private static int BarPercent(double fraction) => (int)Math.Round(Math.Clamp(fraction, 0, 1) * 100);

    private static string RailClass(AccountKind kind) => kind switch
    {
        AccountKind.Spending => "acct-rail-spending",
        AccountKind.Saver => "acct-rail-saver",
        _ => "",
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
