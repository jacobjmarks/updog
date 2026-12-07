namespace Updog.WebApp;

public static class StorageKeys
{
    public const string ApiKey = "api-key";
    public const string DarkMode = "updog:cfg:dark-mode";
    public const string TransactionView = "updog:cfg:transaction-view";

    public const string TransactionsCache = "transactions";
    public const string AccountsCache = "accounts";
    public const string SaversCache = "savers";
    public const string CategoriesCache = "categories";
    public const string TagsCache = "tags";

    public const string TransactionsCoverageFrom = "transactions-coverage-from";
    public const string TransactionsCoverageByAccount = "transactions-coverage-by-account";

    /// <summary>Records the <c>filter[accountStatus]</c> the cached data was fetched with; caches without <c>CURRENT</c> are ignored.</summary>
    public const string CacheAccountStatus = "cache-account-status";
}
