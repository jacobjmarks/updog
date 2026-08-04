using Microsoft.AspNetCore.Components;
using MudBlazor;
using Updog.WebApp.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Layout;

public sealed partial class MainLayout : IDisposable
{
    private readonly CancellationTokenSource _disposeCts = new();
    private bool _disposed;

    [CascadingParameter]
    public AppState AppState { get; set; } = null!;

    [Inject] private IDialogService DialogService { get; set; } = null!;

    [Inject] private LocalStorageService LocalStorageService { get; set; } = null!;

    private MudThemeProvider _mudThemeProvider = null!;

    private bool _isDarkMode;
    private bool IsDarkMode
    {
        get => _isDarkMode;
        set
        {
            _isDarkMode = value;
            LocalStorageService.SetItemAsync("updog:cfg:dark-mode", value).CatchAndLog();
        }
    }

    private string _darkLightModeText = null!;
    private string _darkLightModeIcon = null!;

    private bool _drawerOpen = true;

    protected override async Task OnInitializedAsync()
    {
        try
        {
            await AppState.EnsureReadyAsync(_disposeCts.Token);
        }
        catch (OperationCanceledException) when (_disposeCts.IsCancellationRequested)
        {
            return;
        }

        var (hasThemePreference, themePreference) = await LocalStorageService.TryGetItemAsync<bool?>("updog:cfg:dark-mode");
        if (hasThemePreference)
        {
            IsDarkMode = themePreference ?? await _mudThemeProvider.GetSystemDarkModeAsync();
        }
        else
        {
            // Missing or invalid stored value: reset to current system preference.
            IsDarkMode = await _mudThemeProvider.GetSystemDarkModeAsync();
        }

        UpdateDarkLightModeIcon();
    }

    private void OnMenuButtonClicked()
    {
        _drawerOpen = !_drawerOpen;
    }

    private void ToggleDarkLightMode()
    {
        IsDarkMode = !IsDarkMode;
        UpdateDarkLightModeIcon();
    }

    private void UpdateDarkLightModeIcon()
    {
        if (IsDarkMode)
        {
            _darkLightModeText = "Switch to Light Mode";
            _darkLightModeIcon = Icons.Material.Filled.LightMode;
        }
        else
        {
            _darkLightModeText = "Switch to Dark Mode";
            _darkLightModeIcon = Icons.Material.Filled.DarkMode;
        }
    }

    private async Task OnLogoutButtonClicked()
    {
        var parameters = new DialogParameters<ConfirmDialog>
        {
            { x => x.Message, "Logging out will clear all stored data and we'll need to re-fetch your transactions the next time you log in." },
            { x => x.ConfirmText, "Logout" },
        };
        var options = new DialogOptions { CloseButton = true, FullWidth = true, MaxWidth = MaxWidth.ExtraSmall };
        var dialog = await DialogService.ShowAsync<ConfirmDialog>("Are you sure?", parameters, options);

        var result = await dialog.Result;

        if (result is null || result.Canceled)
            return;

        await AppState.LogoutAsync();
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
