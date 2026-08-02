using System.IO.Compression;
using System.Text.Json;

namespace Updog.WebApp.Services;

/// <summary>Gzip-compresses and caches a list of resources in local storage, to avoid re-fetching from the API.</summary>
public sealed class ResourceCacheService<T>(LocalStorageService localStorage, string cacheKey)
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
        var items = new List<T>();
        await foreach (var item in fetch(ct))
            items.Add(item);

        await _localStorage.SetItemAsync(_dataKey, Compress(items));
        await _localStorage.SetItemAsync(_timestampKey, DateTimeOffset.UtcNow);

        return items;
    }

    private static string Compress(List<T> items)
    {
        var json = JsonSerializer.SerializeToUtf8Bytes(items);

        using var output = new MemoryStream();
        using (var gzip = new GZipStream(output, CompressionLevel.Optimal))
            gzip.Write(json);

        return Convert.ToBase64String(output.ToArray());
    }

    private static List<T> Decompress(string base64)
    {
        var compressed = Convert.FromBase64String(base64);

        using var input = new MemoryStream(compressed);
        using var gzip = new GZipStream(input, CompressionMode.Decompress);
        using var output = new MemoryStream();
        gzip.CopyTo(output);

        return JsonSerializer.Deserialize<List<T>>(output.ToArray()) ?? [];
    }
}
