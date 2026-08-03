using Microsoft.AspNetCore.Components;

namespace Updog.WebApp.Components;

public abstract class AuthenticatedPageBase : ComponentBase
{
    [CascadingParameter]
    protected AppState AppState { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        await AppState.EnsureReadyAsync();
        if (AppState.UserIsLoggedIn)
            await OnAuthenticatedInitializedAsync();
    }

    protected virtual Task OnAuthenticatedInitializedAsync() => Task.CompletedTask;
}
