using Microsoft.JSInterop;

namespace Updog.WebApp.Services;

public sealed class LocalStorageService(IJSRuntime js) : BrowserStorageService(js, "localStorage");
