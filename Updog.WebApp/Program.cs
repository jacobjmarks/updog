using System.Globalization;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using MudBlazor.Services;
using Updog.Core.Models;
using Updog.WebApp;
using Updog.WebApp.Services;

var culture = new CultureInfo("en-AU");
CultureInfo.CurrentCulture = culture;
CultureInfo.CurrentUICulture = culture;
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var builder = WebAssemblyHostBuilder.CreateDefault(args);
builder.RootComponents.Add<App>("#app");
builder.RootComponents.Add<HeadOutlet>("head::after");

builder.Services.AddMudServices(config =>
{
    // The update prompt is the only snackbar; the default top-right spot covers the app bar buttons.
    config.SnackbarConfiguration.PositionClass = MudBlazor.Defaults.Classes.Position.BottomCenter;
});

builder.Services.AddSingleton<ClipboardService>();
builder.Services.AddSingleton<PwaService>();
builder.Services.AddSingleton<LocalStorageService>();
builder.Services.AddSingleton<SessionStorageService>();

void AddSingletonCacheService<T>(string key) where T : Resource
{
    builder.Services.AddSingleton(sp => new ResourceCacheService<T>(sp.GetRequiredService<LocalStorageService>(), key));
    builder.Services.AddSingleton<IResourceCacheService>(sp => sp.GetRequiredService<ResourceCacheService<T>>());
}

AddSingletonCacheService<TransactionResource>(StorageKeys.TransactionsCache);
AddSingletonCacheService<AccountResource>(StorageKeys.AccountsCache);
AddSingletonCacheService<SaverResource>(StorageKeys.SaversCache);
AddSingletonCacheService<CategoryResource>(StorageKeys.CategoriesCache);
AddSingletonCacheService<TagResource>(StorageKeys.TagsCache);

await builder.Build().RunAsync();
