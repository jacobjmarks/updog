using System.Text.Json;
using Microsoft.JSInterop;

namespace Updog.WebApp.Services;

public sealed class SessionStorageService(IJSRuntime js)
{
    public JsonSerializerOptions SerializerOptions { get; } = new();

    private readonly IJSRuntime _js = js;

    public async Task SetItemAsync<T>(string key, T value)
    {
        await _js.InvokeVoidAsync("sessionStorage.setItem", key, JsonSerializer.Serialize(value, SerializerOptions));
    }

    public async Task<T?> GetItemAsync<T>(string key)
    {
        var (_, value) = await TryGetItemAsync<T>(key);
        return value;
    }

    public async Task<(bool Success, T? Value)> TryGetItemAsync<T>(string key)
    {
        var value = await _js.InvokeAsync<string>("sessionStorage.getItem", key);
        if (value is null)
        {
            return (false, default);
        }

        try
        {
            return (true, JsonSerializer.Deserialize<T>(value, SerializerOptions));
        }
        catch (JsonException)
        {
            return (false, default);
        }
    }

    public async Task RemoveItemAsync(string key)
    {
        await _js.InvokeVoidAsync("sessionStorage.removeItem", key);
    }

    public async Task ClearAsync()
    {
        await _js.InvokeVoidAsync("sessionStorage.clear");
    }
}
