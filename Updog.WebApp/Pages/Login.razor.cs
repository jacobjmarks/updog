using Microsoft.AspNetCore.Components;
using MudBlazor;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public partial class Login
{
    [CascadingParameter]
    public AppState AppState { get; set; } = null!;

    [Inject] private NavigationManager NavigationManager { get; set; } = null!;

    public string InputValue { get; set; } = null!;
    public bool RememberMe { get; set; }

    private bool _loggingIn = false;
    private bool _tokenError;
    private string? _tokenErrorText;
    private MudForm loginForm = null!;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await AppState.EnsureReadyAsync();

        if (AppState.UserIsLoggedIn && firstRender)
            NavigationManager.NavigateTo("");
    }

    public async Task OnLoginButtonClicked()
    {
        await loginForm.ValidateAsync();
        if (!loginForm.IsValid)
            return;

        _loggingIn = true;
        _tokenError = false;
        _tokenErrorText = null;

        try
        {
            if (!await AppState.LoginAsync(InputValue, RememberMe))
            {
                _tokenError = true;
                _tokenErrorText = "Invalid token";
            }
            else
            {
                NavigationManager.NavigateTo("");
            }
        }
        finally
        {
            _loggingIn = false;
        }
    }
}
