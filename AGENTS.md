# AGENTS.md

updog: personal-finance viewer for Up Bank, built on the Up Bank API (https://developer.up.com.au). Blazor WebAssembly + MudBlazor, .NET 10.

## Hard constraints

This is a **static WASM web app** (GitHub Pages). All components and libraries must be WASM-compatible.

- No server, no backend proxy. Everything runs in the browser.
- No APIs that throw `PlatformNotSupportedException` in the browser (raw sockets, threads, files, custom `HttpClientHandler`s). Use the `HttpClient`/fetch stack.
- Any external API must allow CORS from the browser.
- The user's API key lives in localStorage ("remember me") or sessionStorage. All data stays in the browser. Never log, transmit elsewhere, or persist the key anywhere else.
- Do not change route URLs or localStorage/sessionStorage key *values*: this would break bookmarks and wipe users' caches.

## Commands

```
dotnet build
dotnet test
dotnet run --project Updog.WebApp      # http://localhost:5186
dotnet publish Updog.WebApp -o out
```

CI/deploy: `.github/workflows/build-test-deploy.yml` — restore → build → `dotnet test` → publish → rewrite `<base href>` in `out/wwwroot/index.html` → deploy (only on `main`). The site is served under a sub-path, so never hardcode absolute URLs/paths (use relative ones).

## Project map

- `Updog.Core/` — no Blazor dependencies.
  - `UpBankApiClient.cs` — HTTP client for the Up API (paging, filters, JSON options).
  - `IUpBankDataSource.cs`, `LiveUpBankDataSource.cs` — data-source abstraction.
  - `TransactionMerge.cs` — pure partial-refresh stop rules and transaction merge ordering (unit-tested).
  - `Insights/` — pure insights calculators returning plain records (no MudBlazor types; pages map results to charts). `SalaryInsightsCalculator` (salary periods + Sankey edges), `SpendingInsightsCalculator` (filters, category buckets, monthly totals), `TotalBalanceInsightsCalculator` (in/out totals, balance-over-time series) and `HomeLoanInsightsCalculator` (drawdown/repayment/interest totals, balance + interest series), all unit-tested.
  - `Models/` — API resource models (`TransactionResource`, `AccountResource`, `MoneyObject`, ...).
  - `Extensions/` — helpers.
- `Updog.WebApp/`
  - `Program.cs` — DI registration, en-AU culture.
  - `Components/` — `AppState` (cascading; auth/session state, `HomeLoanAccountId`; delegates data loading to `DataSyncService`), `AuthenticatedPageBase`, `EnsureAuthenticated`, shared dialogs.
  - `Layout/` — `MainLayout` (nav menu, theme toggle, logout).
  - `Pages/` — routable pages (`.razor` markup + `.razor.cs` code-behind). `Pages/Debug/` = raw resource viewers.
  - `Services/` — `DataSyncService` (plain class: `TryLoadFromCacheAsync`/`FullRefreshAsync`/`PartialRefreshAsync`, reports progress via `Action<string?>`), browser storage wrappers (`BrowserStorageService` base; `LocalStorageService`/`SessionStorageService`), `ResourceCacheService<T>` (gzip+base64 in localStorage), `CachedUpBankDataSource`, `FetchingDataSource` (backfills older transactions from the API when a request exceeds cached coverage).
  - `wwwroot/` — static assets, `index.html`, `404.html` (GitHub Pages SPA fallback).

## Data flow

1. `AppState` validates the API key (`PingAsync`), then loads accounts/transactions/categories/tags from caches or via `FullRefreshAsync`/`PartialRefreshAsync`; `AppState` delegates these to `DataSyncService` (created per login) and then updates `DataIsLoaded`/`HomeLoanAccountId`.
2. Pages inherit `AuthenticatedPageBase`, override `OnAuthenticatedInitializedAsync(CancellationToken ct)`, and use `DisposalToken` for cancellation.
3. Read data via `AppState.DataSource` (`IUpBankDataSource`); do not call `AppState.UpBankApiClient` from pages. Exceptions (each commented in code): `Pages/Transactions` (server-side paging via API page links) and `Pages/Debug/*` (raw viewers with `forceRefresh`). Use `AppState.HomeLoanAccountId` (null = no home loan) rather than re-fetching accounts; use `AccountResourceExtensions.FindHomeLoanAccountId` when you already hold accounts.

## Conventions

- Markup in `.razor`; logic in the `.razor.cs` partial class.
- Pass `CancellationToken` through all async calls.
- Money: use `MoneyObject` values / integer cents; never `double` for money.
- Use named constants rather than repeating strings like `"HOME_LOAN"`, `"SETTLED"`, `"HELD"`, `"api-key"`.
- Home-loan accounts and internal transfers are excluded from spending/income insights (see `TransactionResourceExtensions.IsInternal`).
- SonarAnalyzer runs on build; keep new code free of new warnings. Nullable is enabled.
- Keep new pure calculation logic out of components where practical, so it can be unit tested.

## Adding a page

1. Create `Pages/Foo.razor` (+ `Foo.razor.cs`, `partial class Foo : AuthenticatedPageBase`) with an `@page "/foo"` route.
2. Load data in `OnAuthenticatedInitializedAsync` via `AppState.DataSource`.
3. Add a `MudNavLink` in `Layout/MainLayout.razor`, using `Disabled="@(!AppState.UserIsLoggedIn)"` like the others.
4. Verify with `dotnet build` and `dotnet test`.

## Backlog

Maintainability improvements are tracked in GitHub issues; see `docs/ai-maintainability-plan.md`.
