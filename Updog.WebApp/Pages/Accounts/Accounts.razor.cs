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

    private static int BarPercent(double fraction) => (int)Math.Round(fraction * 100);

    private static string RailClass(AccountKind kind) => kind switch
    {
        AccountKind.Spending => "acct-spending",
        AccountKind.Saver => "acct-saver",
        _ => "",
    };

    // Groups of one repeat their only balance in the header, so only larger groups get a total.
    private static string? GroupTotal(AccountGroup group) =>
        group.Accounts.Count > 1 ? (group.TotalCents / 100m).ToString("C") : null;
}
