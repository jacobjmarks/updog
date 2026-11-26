using System.Text.Json;
using Microsoft.JSInterop;

namespace Updog.WebApp.Services;

/// <summary>JSON wrapper over a browser Web Storage object (<c>localStorage</c> or <c>sessionStorage</c>).</summary>
public abstract class BrowserStorageService(IJSRuntime js, string storageName)
{
    public JsonSerializerOptions SerializerOptions { get; } = new();

    public async Task SetItemAsync<T>(string key, T value)
    {
        await js.InvokeVoidAsync($"{storageName}.setItem", key, JsonSerializer.Serialize(value, SerializerOptions));
    }

    public async Task<T?> GetItemAsync<T>(string key)
    {
        var (_, value) = await TryGetItemAsync<T>(key);
        return value;
    }

    public async Task<(bool Success, T? Value)> TryGetItemAsync<T>(string key)
    {
        var value = await js.InvokeAsync<string>($"{storageName}.getItem", key);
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
        await js.InvokeVoidAsync($"{storageName}.removeItem", key);
    }

    public async Task ClearAsync()
    {
        await js.InvokeVoidAsync($"{storageName}.clear");
    }
}
