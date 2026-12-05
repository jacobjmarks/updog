using Updog.Core;
using Updog.Core.Models;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public partial class Accounts
{
    private bool _loading = true;
    private AccountResource _spendingAccount = null!;
    private AccountResource? _2UpSpendingAccount;
    private List<AccountResource> _savers = [];
    private List<AccountResource> _2UpSavers = [];
    private AccountResource? _homeLoanAccount;

    protected override async Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        _loading = true;
        try
        {
            foreach (var account in await AppState.DataSource.GetAccountsAsync(ct))
            {
                if (account.Attributes.AccountType == AccountTypes.Transactional)
                {
                    if (account.Attributes.OwnershipType == AccountOwnershipTypes.Joint)
                        _2UpSpendingAccount = account;
                    else
                        _spendingAccount = account;
                }
                else if (account.Attributes.AccountType == AccountTypes.Saver)
                {
                    if (account.Attributes.OwnershipType == AccountOwnershipTypes.Joint)
                        _2UpSavers.Add(account);
                    else
                        _savers.Add(account);
                }
                else if (account.IsHomeLoan())
                {
                    _homeLoanAccount = account;
                }
            }
        }
        finally
        {
            _loading = false;
        }
    }
}
