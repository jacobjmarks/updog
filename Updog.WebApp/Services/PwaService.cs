using Microsoft.JSInterop;

namespace Updog.WebApp.Services;

/// <summary>Bridge to the PWA glue in <c>wwwroot/js/app.js</c>: install prompt, pending app updates and the browser theme colour.</summary>
public sealed class PwaService(IJSRuntime js) : IDisposable
{
    private const string DarkThemeColor = "#27272f";
    private const string LightThemeColor = "#594AE2";

    private DotNetObjectReference<PwaService>? _self;

    /// <summary>The browser offers a one-tap install (Chromium); Safari and Firefox have no such prompt.</summary>
    public bool CanInstall { get; private set; }

    /// <summary>Already running as an installed app.</summary>
    public bool IsInstalled { get; private set; }

    public bool IsIos { get; private set; }

    /// <summary>A newer version has been downloaded and is waiting for <see cref="ApplyUpdateAsync"/>.</summary>
    public bool UpdateAvailable { get; private set; }

    public event Action? Changed;

    public async Task InitializeAsync()
    {
        if (_self is not null)
            return;

        _self = DotNetObjectReference.Create(this);
        await js.InvokeVoidAsync("updogPwa.subscribe", _self);
        await RefreshAsync();
    }

    public async Task<bool> InstallAsync()
    {
        var outcome = await js.InvokeAsync<string>("updogPwa.promptInstall");
        await RefreshAsync();
        return outcome == "accepted";
    }

    public async Task ApplyUpdateAsync() => await js.InvokeVoidAsync("updogPwa.applyUpdate");

    public async Task SetThemeColorAsync(bool isDarkMode) =>
        await js.InvokeVoidAsync("updogPwa.setThemeColor", isDarkMode ? DarkThemeColor : LightThemeColor);

    [JSInvokable]
    public async Task OnChanged() => await RefreshAsync();

    private async Task RefreshAsync()
    {
        var state = await js.InvokeAsync<PwaState>("updogPwa.getState");
        CanInstall = state.CanInstall;
        IsInstalled = state.IsInstalled;
        IsIos = state.IsIos;
        UpdateAvailable = state.UpdateAvailable;
        Changed?.Invoke();
    }

    public void Dispose() => _self?.Dispose();

    public sealed class PwaState
    {
        public bool CanInstall { get; init; }
        public bool IsInstalled { get; init; }
        public bool IsIos { get; init; }
        public bool UpdateAvailable { get; init; }
    }
}
