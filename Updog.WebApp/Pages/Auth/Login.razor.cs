using Microsoft.AspNetCore.Components;
using MudBlazor;
using Updog.WebApp.Components;

namespace Updog.WebApp.Pages;

public sealed partial class Login : IDisposable
{
    private readonly CancellationTokenSource _disposeCts = new();
    private bool _disposed;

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
        try
        {
            await AppState.EnsureReadyAsync(_disposeCts.Token);
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
        {
            // Expected when component is disposed during readiness check.
            return;
        }

        if (AppState.IsAuthenticated && firstRender)
            NavigationManager.NavigateTo(AppState.DataIsLoaded ? "" : "get-started");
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
            if (!await AppState.LoginAsync(InputValue, RememberMe, _disposeCts.Token))
            {
                _tokenError = true;
                _tokenErrorText = "Invalid token";
            }
            else
            {
                NavigationManager.NavigateTo(AppState.DataIsLoaded ? "" : "get-started");
            }
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
        {
            // Expected when component is disposed during login.
        }
        finally
        {
            _loggingIn = false;
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;

        _disposed = true;
        _disposeCts.Cancel();
        _disposeCts.Dispose();
        GC.SuppressFinalize(this);
    }
}
