using Updog.Core.Models;

namespace Updog.Core;

public sealed class LiveUpBankDataSource(UpBankApiClient client) : IUpBankDataSource
{
    public async Task<IReadOnlyList<AccountResource>> GetAccountsAsync(CancellationToken ct = default) =>
        await client.GetAllAccountsAsync(ct: ct).ToListAsync(ct);

    public async Task<IReadOnlyList<SaverResource>> GetSaversAsync(CancellationToken ct = default) =>
        await client.GetAllSaversAsync(ct: ct).ToListAsync(ct);

    public async Task<IReadOnlyList<TransactionResource>> GetTransactionsAsync(
        DateTimeOffset? since = null,
        DateTimeOffset? until = null,
        string? accountId = null,
        CancellationToken ct = default) =>
        accountId is not null
            ? await client.GetAllTransactionsByAccountAsync(accountId, ct: ct).ToListAsync(ct)
            : await client.GetAllTransactionsAsync(filterSince: since, filterUntil: until, ct: ct).ToListAsync(ct);

    public async Task<IReadOnlyList<CategoryResource>> GetCategoriesAsync(CancellationToken ct = default) =>
        await client.GetCategoriesAsync(ct: ct);

    public async Task<IReadOnlyList<TagResource>> GetTagsAsync(CancellationToken ct = default) =>
        await client.GetAllTagsAsync(ct: ct).ToListAsync(ct);
}
