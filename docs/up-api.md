# Up API notes

Derived from code. Official docs: https://developer.up.com.au. `[unverified]` = not confirmed in code or Up docs.

## Access and auth
- Base URL `https://api.up.com.au`; all paths under `api/v1/` (`Updog.Core/UpBankApiClient.cs`).
- Auth: `Authorization: Bearer <token>`, set once in the client's default headers.
- Key check: `GET api/v1/util/ping`; success status = valid key. Run on login and on startup when a key is stored (`AppState`).
- Key storage: localStorage `api-key` ("remember me") or sessionStorage. Never log or persist elsewhere.
- Browser-only: plain `new HttpClient()` under WASM (fetch). Requests go straight from the browser to api.up.com.au, no proxy, so Up must allow CORS. The CORS headers are `[unverified]` (not checked in repo).

## Endpoints used
| Client method | Path | Paged | Filters |
|---|---|---|---|
| `GetAccountsAsync` | `accounts` | yes | `filter[accountType]`, `filter[ownershipType]` (app only uses `HOME_LOAN`) |
| `GetTransactionsAsync` | `transactions` | yes | `filter[since]`, `filter[until]`, `filter[status]`, `filter[category]`, `filter[tag]` |
| `GetTransactionsByAccountAsync` | `accounts/{id}/transactions` | yes | same as above |
| `GetCategoriesAsync` | `categories` | no (`{ data: [] }`) | `filter[parent]` |
| `GetTagsAsync` | `tags` | yes | none |

- App callers pass only `since`/`until` for transactions; status/category/tag filters are unused by callers found in code.
- Dates are sent as ISO-8601 (`DateTimeOffset.ToString("o")`).

## Pagination
- `GetAll*` extensions request `page[size]=100`.
- First page via the filtered query, then follow `links.next` verbatim (absolute URL) until null. `links.prev` unused.
- Assumes `links.next` keeps the original filters `[unverified]`. Max page size 100 `[unverified]`.

## Resource shapes (`Updog.Core/Models`)
- `Resource`: `id`, `type`, plus `RawJson` (verbatim JSON captured by `RawJsonCapturingConverter`; used for cache round-trip). Unknown fields go to `ExtensionData`.
- `AccountResource.Attributes`: `displayName`, `accountType` (e.g. `HOME_LOAN`), `ownershipType`, `balance`, `createdAt`.
- `TransactionResource.Attributes`: `status` (`HELD`|`SETTLED`), `description`, `rawText`, `message`, `amount`, `foreignAmount`, `cardPurchaseMethod`, `createdAt`, `settledAt`, `transactionType` (nullable; code checks `"Interest"`, `"Transfer"`), `note`, `isCategorizable`, `performingCustomer`.
- `TransactionResource.Relationships`: `account`, `transferAccount`, `category`, `parentCategory`, `tags` (list; tag `id` is the label).
- `CategoryResource`: `attributes.name`, `relationships.parent`.
- `TagResource`: `id` is the label and unique key.
- `MoneyObject`: `currencyCode`, `value` (decimal string), `valueInBaseUnits` (int, cents for AUD). Do arithmetic on base units, never `double`. Display via `ToDisplayString()`.
- Timestamps are `DateTimeOffset`. In-memory date filtering uses `createdAt`, not `settledAt`.
- Round-ups: no round-up-specific code exists in repo.

## HELD vs SETTLED
- Constants: `TransactionStatuses.Held` / `Settled` (`UpConstants.cs`).
- UI shows HELD rows with a "PENDING" caption (`Pages/Transactions.razor`).
- `PartialRefreshAsync` scans newest-first and stops when:
  - a fetched item is already cached **and** SETTLED (`hitStableCache`), or
  - an item is at or older than the oldest cached HELD (`pastOldestHeld`).
- Only SETTLED cache hits count as stable, so HELD items are re-fetched. Reason is inferred, not commented in code: pending amounts/status can change before settling.
- Merge: fetched items replace cached by `id`; cached items not returned are kept.

## Internal transfers and home loan (`TransactionResourceExtensions.IsInternal`)
Checked in order; `homeLoanAccountId` may be null:
1. `transferAccount == homeLoan` → **not** internal (loan repayments count as spending).
2. `account == homeLoan` → internal.
3. `transactionType == "Interest"` → internal.
4. `transactionType == "Transfer"` → internal.
5. otherwise → not internal.

- Quirk: with no home-loan account, step 1 matches any transaction without `transferAccount` (`null == null`), so `IsInternal` returns false for all of them, including Interest/Transfer. Derived from reading code; no test covers `IsInternal`.
- Callers: `InsightsSpending`, `InsightsSalary`, `InsightsTotalBalance`, `Debug/Transactions` (filter).

## Caching and coverage
localStorage keys (`Updog.WebApp/StorageKeys.cs`; cache entries stored as `<key>-cache`):
- `transactions-cache`, `accounts-cache`, `categories-cache`, `tags-cache`: gzip + base64 JSON array (`ResourceCacheService<T>`), writing `RawJson` verbatim. Timestamp in `<key>-cache-updated-at`.
- `transactions-coverage-from`: oldest date the global transaction cache covers.
- `transactions-coverage-by-account`: map of accountId → oldest covered date.

Flows:
- **Startup/login**: `TryLoadFromCacheAsync` loads all four caches if present. Otherwise data is not loaded; the user clicks "Proceed" on GetStarted to run `FullRefreshAsync`.
- **FullRefresh**: transactions since now minus 12 months (no `until`), then accounts, categories, tags. Sets global coverage, clears per-account coverage.
- **PartialRefresh**: no cached transactions → FullRefresh. Else newest-first fetch with the stop rules above, then full accounts/categories/tags. Coverage unchanged.
- **FetchingDataSource.GetTransactionsAsync**: if `since` is older than coverage, fetches only the gap `[since, coverageFrom)` via `filter[since]`/`filter[until]`, merges with dedupe by `id`, updates coverage. Account-scoped requests use that account's coverage, falling back to global. Results then come from memory (`CachedUpBankDataSource`, LINQ on `createdAt`).
- `FetchingDataSource.MergeAndPersistTransactionsAsync` is public but has no callers (dead code).
- **Logout**: clears all four caches, `api-key`, and both coverage keys.
- `filter[until]` inclusive vs exclusive is `[unverified]`. Overlap is harmless because merge dedupes by id.

## CORS / WASM notes
- No custom `HttpClientHandler` or raw sockets (AGENTS.md constraint); keep to `HttpClient`.
- All calls are relative to the Up base URL; the app's own URLs must stay relative (sub-path hosting).
