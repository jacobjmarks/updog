using Microsoft.AspNetCore.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Components;

public sealed partial class InstallPanel : IDisposable
{
    [Inject] private PwaService PwaService { get; set; } = null!;

    protected override async Task OnInitializedAsync()
    {
        PwaService.Changed += OnPwaChanged;
        await PwaService.InitializeAsync();
    }

    private Task OnInstallClicked() => PwaService.InstallAsync();

    private void OnPwaChanged() => _ = InvokeAsync(StateHasChanged);

    public void Dispose() => PwaService.Changed -= OnPwaChanged;
}
