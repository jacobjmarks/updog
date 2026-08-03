using Microsoft.AspNetCore.Components;

namespace Updog.WebApp.Components;

public abstract class AuthenticatedPageBase : ComponentBase, IDisposable
{
    private readonly CancellationTokenSource _disposeCts = new();
    private bool _disposed;

    [CascadingParameter]
    protected AppState AppState { get; set; } = null!;

    protected CancellationToken DisposalToken => _disposeCts.Token;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            _disposeCts.Token.ThrowIfCancellationRequested();
            await AppState.EnsureReadyAsync(_disposeCts.Token);
            if (AppState.UserIsLoggedIn && !_disposeCts.IsCancellationRequested)
                await OnAuthenticatedInitializedAsync(_disposeCts.Token);
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
        {
            // Expected when component is disposed during async initialization.
        }
    }

    protected virtual Task OnAuthenticatedInitializedAsync(CancellationToken ct) => Task.CompletedTask;

    public void Dispose()
    {
        Dispose(true);
        GC.SuppressFinalize(this);
    }

    protected virtual void Dispose(bool disposing)
    {
        if (_disposed)
            return;

        _disposed = true;
        if (!disposing)
            return;

        _disposeCts.Cancel();
        _disposeCts.Dispose();
    }
}
