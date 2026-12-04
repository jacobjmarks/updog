using System.IO.Compression;
using System.Text.Json;
using Updog.Core;
using Updog.Core.Models;

namespace Updog.WebApp.Services;

public interface IResourceCacheService
{
    Task ClearAsync();
}

/// <summary>Gzip-compresses and caches a list of resources in local storage, to avoid re-fetching from the API.</summary>
public sealed class ResourceCacheService<T>(LocalStorageService localStorage, string cacheKey) : IResourceCacheService where T : Resource
{
    private readonly LocalStorageService _localStorage = localStorage;
    private readonly string _dataKey = $"{cacheKey}-cache";
    private readonly string _timestampKey = $"{cacheKey}-cache-updated-at";

    public Task<DateTimeOffset?> GetCacheTimestampAsync()
        => _localStorage.GetItemAsync<DateTimeOffset?>(_timestampKey);

    public async Task<List<T>?> TryGetCachedAsync()
    {
        var (success, compressed) = await _localStorage.TryGetItemAsync<string>(_dataKey);
        if (!success || string.IsNullOrEmpty(compressed))
            return null;

        try
        {
            return Decompress(compressed);
        }
        catch (Exception ex) when (ex is FormatException or InvalidDataException or JsonException)
        {
            return null;
        }
    }

    public async Task<List<T>> GetOrRefreshAsync(Func<CancellationToken, IAsyncEnumerable<T>> fetch, CancellationToken ct = default)
    {
        var cached = await TryGetCachedAsync();
        return cached ?? await RefreshAsync(fetch, ct);
    }

    public async Task<List<T>> RefreshAsync(Func<CancellationToken, IAsyncEnumerable<T>> fetch, CancellationToken ct = default)
    {
        var items = await fetch(ct).ToListAsync(ct);
        ct.ThrowIfCancellationRequested();
        await SaveAsync(items, ct);
        return items;
    }

    public async Task SaveAsync(List<T> items, CancellationToken ct = default)
    {
        await _localStorage.SetItemAsync(_dataKey, Compress(items));
        ct.ThrowIfCancellationRequested();
        await _localStorage.SetItemAsync(_timestampKey, DateTimeOffset.UtcNow);
    }

    private static string Compress(List<T> items)
    {
        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal))
        using (var writer = new Utf8JsonWriter(gzip))
        {
            writer.WriteStartArray();
            foreach (var item in items)
            {
                // Write the API's original raw JSON verbatim rather than re-serializing the DTO, so it
                // survives the cache round-trip (RawJson is otherwise excluded from normal serialization).
                if (item.RawJson is { } rawJson)
                    writer.WriteRawValue(rawJson, skipInputValidation: true);
                else
                    JsonSerializer.Serialize(writer, item);
            }
            writer.WriteEndArray();
        }

        return Convert.ToBase64String(output.ToArray());
    }

    public async Task ClearAsync()
    {
        await _localStorage.RemoveItemAsync(_dataKey);
        await _localStorage.RemoveItemAsync(_timestampKey);
    }

    private static List<T> Decompress(string base64)
    {
        var compressed = Convert.FromBase64String(base64);

        using var input = new MemoryStream(compressed);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);

        return JsonSerializer.Deserialize<List<T>>(output.ToArray(), UpBankApiClient.JsonOptions) ?? [];
    }
}
