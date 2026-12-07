using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Runtime.CompilerServices;
using System.Text.Json;
using Updog.Core.Models;

namespace Updog.Core;

public sealed class UpBankApiClient : IDisposable
{
    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        Converters =
        {
            new RawJsonCapturingConverter<AccountResource>(),
            new RawJsonCapturingConverter<TransactionResource>(),
            new RawJsonCapturingConverter<CategoryResource>(),
            new RawJsonCapturingConverter<TagResource>(),
            new RawJsonCapturingConverter<SaverResource>(),
        },
    };

    internal readonly HttpClient _httpClient = new();

    public UpBankApiClient(string apiKey)
    {
        _httpClient.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);
        _httpClient.BaseAddress = new Uri("https://api.up.com.au");
    }

    public static async Task<bool> PingAsync(string apiKey, CancellationToken ct = default)
    {
        using var up = new UpBankApiClient(apiKey);
        return await up.PingAsync(ct);
    }

    public async Task<bool> PingAsync(CancellationToken ct = default)
    {
        using var response = await _httpClient.GetAsync("api/v1/util/ping", ct);
        return response.IsSuccessStatusCode;
    }

    public async Task<PagedResource<AccountResource>> GetAccountsAsync(
        int? pageSize = null,
        string? filterAccountType = null,
        string? filterOwnershipType = null,
        string? filterAccountStatus = null,
        CancellationToken ct = default)
    {
        var qs = new QueryBuilder();
        if (pageSize != null)
            qs = qs.Add("page[size]", ClampPageSize(pageSize.Value));
        if (filterAccountType != null)
            qs = qs.Add("filter[accountType]", filterAccountType);
        if (filterOwnershipType != null)
            qs = qs.Add("filter[ownershipType]", filterOwnershipType);
        if (filterAccountStatus != null)
            qs = qs.Add("filter[accountStatus]", filterAccountStatus);

        using var response = await _httpClient.GetAsync("api/v1/accounts" + qs, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PagedResource<AccountResource>>(JsonOptions, ct) ?? throw new JsonException();
    }

    public async Task<PagedResource<TransactionResource>> GetTransactionsAsync(
        int? pageSize = null,
        string? filterStatus = null,
        DateTimeOffset? filterSince = null,
        DateTimeOffset? filterUntil = null,
        string? filterCategory = null,
        string? filterTag = null,
        string? filterAccountStatus = null,
        CancellationToken ct = default)
    {
        var qs = new QueryBuilder();
        if (pageSize != null)
            qs = qs.Add("page[size]", ClampPageSize(pageSize.Value));
        if (filterStatus != null)
            qs = qs.Add("filter[status]", filterStatus);
        if (filterSince.HasValue)
            qs = qs.Add("filter[since]", filterSince.Value.ToString("o"));
        if (filterUntil.HasValue)
            qs = qs.Add("filter[until]", filterUntil.Value.ToString("o"));
        if (filterCategory != null)
            qs = qs.Add("filter[category]", filterCategory);
        if (filterTag != null)
            qs = qs.Add("filter[tag]", filterTag);
        if (filterAccountStatus != null)
            qs = qs.Add("filter[accountStatus]", filterAccountStatus);

        using var response = await _httpClient.GetAsync("api/v1/transactions" + qs, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PagedResource<TransactionResource>>(JsonOptions, ct) ?? throw new JsonException();
    }

    public async Task<PagedResource<TransactionResource>> GetTransactionsByAccountAsync(
        string accountId,
        int? pageSize = null,
        string? filterStatus = null,
        DateTimeOffset? filterSince = null,
        DateTimeOffset? filterUntil = null,
        string? filterCategory = null,
        string? filterTag = null,
        string? filterAccountStatus = null,
        CancellationToken ct = default)
    {
        var qs = new QueryBuilder();
        if (pageSize != null)
            qs = qs.Add("page[size]", ClampPageSize(pageSize.Value));
        if (filterStatus != null)
            qs = qs.Add("filter[status]", filterStatus);
        if (filterSince.HasValue)
            qs = qs.Add("filter[since]", filterSince.Value.ToString("o"));
        if (filterUntil.HasValue)
            qs = qs.Add("filter[until]", filterUntil.Value.ToString("o"));
        if (filterCategory != null)
            qs = qs.Add("filter[category]", filterCategory);
        if (filterTag != null)
            qs = qs.Add("filter[tag]", filterTag);
        if (filterAccountStatus != null)
            qs = qs.Add("filter[accountStatus]", filterAccountStatus);

        using var response = await _httpClient.GetAsync($"api/v1/accounts/{accountId}/transactions" + qs, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PagedResource<TransactionResource>>(JsonOptions, ct) ?? throw new JsonException();
    }

    /// <summary>Lists active savers. Takes no filters: the endpoint returns current lifecycles only.</summary>
    public async Task<PagedResource<SaverResource>> GetSaversAsync(
        int? pageSize = null, CancellationToken ct = default)
    {
        var qs = new QueryBuilder();
        if (pageSize != null)
            qs = qs.Add("page[size]", ClampPageSize(pageSize.Value));

        using var response = await _httpClient.GetAsync("api/v1/savers" + qs, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PagedResource<SaverResource>>(JsonOptions, ct) ?? throw new JsonException();
    }

    public async Task<T> GetAsync<T>(string url, CancellationToken ct = default)
    {
        using var response = await _httpClient.GetAsync(url, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions, ct) ?? throw new JsonException();
    }

    /// <summary>Retrieves all categories and their ancestry. This endpoint is not paginated.</summary>
    public async Task<IReadOnlyList<CategoryResource>> GetCategoriesAsync(
        string? filterParent = null, CancellationToken ct = default)
    {
        var qs = new QueryBuilder();
        if (filterParent != null)
            qs = qs.Add("filter[parent]", filterParent);

        using var response = await _httpClient.GetAsync("api/v1/categories" + qs, ct);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<CategoriesResponse>(JsonOptions, ct) ?? throw new JsonException();
        return result.Data;
    }

    public async Task<PagedResource<TagResource>> GetTagsAsync(
        int? pageSize = null, CancellationToken ct = default)
    {
        var qs = new QueryBuilder();
        if (pageSize != null)
            qs = qs.Add("page[size]", ClampPageSize(pageSize.Value));

        using var response = await _httpClient.GetAsync("api/v1/tags" + qs, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<PagedResource<TagResource>>(JsonOptions, ct) ?? throw new JsonException();
    }

    public void Dispose()
    {
        _httpClient?.Dispose();
    }

    private static string ClampPageSize(int pageSize) => Math.Clamp(pageSize, 1, PageSizes.Max).ToString();

    private sealed class QueryBuilder(string query = "")
    {
        public QueryBuilder Add(string key, string? value) =>
            new($"{query}{(query.Length == 0 ? "?" : "&")}{Uri.EscapeDataString(key)}={Uri.EscapeDataString(value ?? string.Empty)}");

        public override string ToString() => query;
    }
}

public static class UpBankApiClientExtensions
{
    public static IAsyncEnumerable<AccountResource> GetAllAccountsAsync(
        this UpBankApiClient client,
        int pageSize = PageSizes.Default,
        string? filterAccountType = null,
        string? filterOwnershipType = null,
        string? filterAccountStatus = null,
        CancellationToken ct = default)
    {
        return Exhaust(client, (c, token) => c.GetAccountsAsync(
            pageSize: pageSize,
            filterAccountType: filterAccountType,
            filterOwnershipType: filterOwnershipType,
            filterAccountStatus: filterAccountStatus,
            ct: token), ct);
    }

    public static IAsyncEnumerable<TagResource> GetAllTagsAsync(
        this UpBankApiClient client,
        int pageSize = PageSizes.Default,
        CancellationToken ct = default)
    {
        return Exhaust(client, (c, token) => c.GetTagsAsync(pageSize: pageSize, ct: token), ct);
    }

    public static IAsyncEnumerable<SaverResource> GetAllSaversAsync(
        this UpBankApiClient client,
        int pageSize = PageSizes.Default,
        CancellationToken ct = default)
    {
        return Exhaust(client, (c, token) => c.GetSaversAsync(pageSize: pageSize, ct: token), ct);
    }

    public static IAsyncEnumerable<TransactionResource> GetAllTransactionsAsync(
        this UpBankApiClient client,
        int pageSize = PageSizes.Default,
        DateTimeOffset? filterSince = null,
        string? filterStatus = null,
        DateTimeOffset? filterUntil = null,
        string? filterCategory = null,
        string? filterTag = null,
        string? filterAccountStatus = null,
        CancellationToken ct = default)
    {
        return Exhaust(client, (c, token) => c.GetTransactionsAsync(
            pageSize: pageSize,
            filterStatus: filterStatus,
            filterSince: filterSince,
            filterUntil: filterUntil,
            filterCategory: filterCategory,
            filterTag: filterTag,
            filterAccountStatus: filterAccountStatus,
            ct: token), ct);
    }

    public static IAsyncEnumerable<TransactionResource> GetAllTransactionsByAccountAsync(
        this UpBankApiClient client,
        string accountId,
        int pageSize = PageSizes.Default,
        DateTimeOffset? filterSince = null,
        string? filterStatus = null,
        DateTimeOffset? filterUntil = null,
        string? filterCategory = null,
        string? filterTag = null,
        string? filterAccountStatus = null,
        CancellationToken ct = default)
    {
        return Exhaust(client, (c, token) => c.GetTransactionsByAccountAsync(
            accountId,
            pageSize: pageSize,
            filterStatus: filterStatus,
            filterSince: filterSince,
            filterUntil: filterUntil,
            filterCategory: filterCategory,
            filterTag: filterTag,
            filterAccountStatus: filterAccountStatus,
            ct: token), ct);
    }

    private static async IAsyncEnumerable<T> Exhaust<T>(UpBankApiClient client, Func<UpBankApiClient, CancellationToken, Task<PagedResource<T>>> getFirstPage, [EnumeratorCancellation] CancellationToken ct = default)
    {
        var currentPage = await getFirstPage(client, ct);
        foreach (var resource in currentPage.Data)
        {
            ct.ThrowIfCancellationRequested();
            yield return resource;
        }

        var nextPageUrl = currentPage.Links.Next;

        while (nextPageUrl != null)
        {
            ct.ThrowIfCancellationRequested();
            using var response = await client._httpClient.GetAsync(nextPageUrl, ct);
            response.EnsureSuccessStatusCode();

            currentPage = await response.Content.ReadFromJsonAsync<PagedResource<T>>(UpBankApiClient.JsonOptions, ct) ?? throw new JsonException();
            foreach (var resource in currentPage.Data)
            {
                ct.ThrowIfCancellationRequested();
                yield return resource;
            }

            nextPageUrl = currentPage.Links.Next;
        }
    }
}
