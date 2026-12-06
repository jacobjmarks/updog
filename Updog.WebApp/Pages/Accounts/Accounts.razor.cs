using Updog.Core.Models;

namespace Updog.WebApp.Pages;

public partial class Accounts
{
    private bool _loading = true;
    private IReadOnlyList<AccountGroup> _groups = [];

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        _loading = true;
        try
        {
            _groups = AccountGrouping.Group(await AppState.DataSource.GetAccountsAsync(ct));
        }
        finally
        {
            _loading = false;
        }
    }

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
