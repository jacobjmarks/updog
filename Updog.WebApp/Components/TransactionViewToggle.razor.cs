using Microsoft.AspNetCore.Components;
using Updog.WebApp.Services;

namespace Updog.WebApp.Components;

/// <summary>Controls for <see cref="TransactionViewOptions"/>. The choice is remembered in localStorage and shared by
/// every page that uses this control.</summary>
public sealed partial class TransactionViewToggle
{
    [Inject] private LocalStorageService LocalStorageService { get; set; } = null!;

    [Parameter] public TransactionViewOptions Options { get; set; } = new();
    [Parameter] public EventCallback<TransactionViewOptions> OptionsChanged { get; set; }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        var (found, stored) = await LocalStorageService.TryGetItemAsync<TransactionViewOptions>(StorageKeys.TransactionView);
        if (found && stored is not null)
            await OptionsChanged.InvokeAsync(stored);
    }

    private bool Compact => Options.Style == TransactionViewStyle.Compact;

    private Task OnCompactChanged(bool compact) =>
        Update(Options with { Style = compact ? TransactionViewStyle.Compact : TransactionViewStyle.Default });

    private Task OnGroupByDayChanged(bool groupByDay) => Update(Options with { GroupByDay = groupByDay });

    private async Task Update(TransactionViewOptions options)
    {
        await OptionsChanged.InvokeAsync(options);
        await LocalStorageService.SetItemAsync(StorageKeys.TransactionView, options);
    }
}
