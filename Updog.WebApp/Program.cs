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

builder.Services.AddMudServices();

builder.Services.AddSingleton<ClipboardService>();
builder.Services.AddSingleton<LocalStorageService>();
builder.Services.AddSingleton<SessionStorageService>();
builder.Services.AddSingleton(sp => new ResourceCacheService<TransactionResource>(sp.GetRequiredService<LocalStorageService>(), "transactions"));
builder.Services.AddSingleton(sp => new ResourceCacheService<AccountResource>(sp.GetRequiredService<LocalStorageService>(), "accounts"));
builder.Services.AddSingleton(sp => new ResourceCacheService<CategoryResource>(sp.GetRequiredService<LocalStorageService>(), "categories"));
builder.Services.AddSingleton(sp => new ResourceCacheService<TagResource>(sp.GetRequiredService<LocalStorageService>(), "tags"));

await builder.Build().RunAsync();
