using Microsoft.JSInterop;

namespace Updog.WebApp.Services;

public sealed class SessionStorageService(IJSRuntime js) : BrowserStorageService(js, "sessionStorage");
