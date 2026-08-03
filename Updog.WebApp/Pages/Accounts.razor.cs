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
            var up = AppState.UpBankApiClient;

            await foreach (var account in up.GetAllAccountsAsync(ct: ct))
            {
                ct.ThrowIfCancellationRequested();
                if (account.Attributes.AccountType == "TRANSACTIONAL")
                {
                    if (account.Attributes.OwnershipType == "JOINT")
                        _2UpSpendingAccount = account;
                    else
                        _spendingAccount = account;
                }
                else if (account.Attributes.AccountType == "SAVER")
                {
                    if (account.Attributes.OwnershipType == "JOINT")
                        _2UpSavers.Add(account);
                    else
                        _savers.Add(account);
                }
                else if (account.Attributes.AccountType == "HOME_LOAN")
                {
                    _homeLoanAccount = account;
                }
            }

            ct.ThrowIfCancellationRequested();
        }
        finally
        {
            _loading = false;
        }
    }
}
