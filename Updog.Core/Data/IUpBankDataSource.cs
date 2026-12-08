using Updog.Core.Models;

namespace Updog.Core;

public interface IUpBankDataSource
{
    Task<IReadOnlyList<AccountResource>> GetAccountsAsync(CancellationToken ct = default);

    Task<IReadOnlyList<SaverResource>> GetSaversAsync(CancellationToken ct = default);

    Task<IReadOnlyList<TransactionResource>> GetTransactionsAsync(
        DateTimeOffset? since = null,
        DateTimeOffset? until = null,
        string? accountId = null,
        CancellationToken ct = default);

    Task<IReadOnlyList<CategoryResource>> GetCategoriesAsync(CancellationToken ct = default);

    Task<IReadOnlyList<TagResource>> GetTagsAsync(CancellationToken ct = default);
}
