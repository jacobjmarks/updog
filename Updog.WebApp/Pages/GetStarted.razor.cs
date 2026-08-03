using Microsoft.AspNetCore.Components;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public sealed partial class GetStarted : AuthenticatedPageBase
{
    [Inject] private NavigationManager NavigationManager { get; set; } = null!;

    private bool _loading;

    protected override Task OnAuthenticatedInitializedAsync(CancellationToken ct)
    {
        if (AppState.DataIsLoaded)
            NavigationManager.NavigateTo("");
        return Task.CompletedTask;
    }

    private async Task OnProceedClicked()
    {
        _loading = true;
        try
        {
            await AppState.FullRefreshAsync(DisposalToken);
            NavigationManager.NavigateTo("");
        }
        catch (OperationCanceledException) when (DisposalToken.IsCancellationRequested) { /* disposal */ }
        finally
        {
            _loading = false;
        }
    }

    private async Task OnNevermindClicked()
    {
        await AppState.LogoutAsync();
    }
}
