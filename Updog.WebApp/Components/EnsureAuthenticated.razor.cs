using Microsoft.AspNetCore.Components;

namespace Updog.WebApp.Components;

public sealed partial class EnsureAuthenticated : IDisposable
{
    private readonly CancellationTokenSource _disposeCts = new();
    private bool _disposed;

    [CascadingParameter]
    public AppState AppState { get; set; } = null!;

    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    [Inject] private NavigationManager NavigationManager { get; set; } = null!;

    private bool _isAuthenticated;

    protected override async Task OnParametersSetAsync()
    {
        try
        {
            await AppState.EnsureReadyAsync(_disposeCts.Token);
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
        {
            return;
        }

        _isAuthenticated = AppState.UserIsLoggedIn;
        if (!_isAuthenticated)
            NavigationManager.NavigateTo("login");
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
