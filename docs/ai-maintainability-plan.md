# AI-maintainability improvement plan

Goal: make updog easier for AI coding agents to maintain/extend. Tasks are ordered; each is self-contained and sized for one agent session. Suggested model in brackets. Do one task per PR/commit. After every task: `dotnet build` and `dotnet test` must pass, and app behaviour must be unchanged unless the task says otherwise.

Hard constraint for every task: **app is a static Blazor WASM site (.NET 10, MudBlazor). No server, no threads/sockets/files/custom `HttpClientHandler`. Anything in `Updog.Core` must stay WASM-safe.**

---

## Current-state findings (for context)

- No `README.md`, `AGENTS.md`, or test project. CI runs `dotnet test` but there is nothing to test.
- Business logic lives in page code-behind: `Pages/InsightsSalary.razor.cs` (~24KB), `Pages/InsightsSpending.razor.cs` (~14KB), `Pages/InsightsTotalBalance.razor.cs` (`ComputeInOut`), `Pages/HomeLoan.razor.cs`. Not unit-testable.
- Data access is inconsistent. `AppState.DataSource` (cached + backfilling) exists, but several pages call `AppState.UpBankApiClient` directly (live API): `InsightsSalary`, `InsightsSpending`, `HomeLoan`, `Transactions`, `Debug/*`. E.g. salary/spending pages fetch all accounts live just to find the home-loan account id.
- Magic strings repeated across files: `"HOME_LOAN"` (8+ places), `"SETTLED"`, `"HELD"`, `"Salary"`, localStorage keys (`"api-key"`, cache keys in `Program.cs`, coverage keys in `FetchingDataSource`).
- `Components/AppState.razor.cs` mixes auth, session storage, data sync and cache loading. `FullRefreshAsync`/`PartialRefreshAsync` duplicate the accounts/categories/tags fetch blocks. Home-loan detection is repeated 3x.
- `LocalStorageService` and `SessionStorageService` are near-identical.
- `Pages/` is flat; insights pages use an `Insights*` name prefix instead of a folder; `InsightsTimeframe.cs` (shared model) lives in `Pages/`.
- `Microsoft.AspNetCore.Http.Abstractions` 2.3.11 (old, server-oriented package) referenced by both projects — check what it's used for (likely `QueryString`/`QueryHelpers`).

---

## Task 1 — Add `AGENTS.md` + `README.md` [Haiku]

Create `AGENTS.md` at repo root (and `CLAUDE.md` containing just `See AGENTS.md`; optionally `.github/copilot-instructions.md` with the same one-liner). Keep it under ~120 lines, imperative, factual. Sections:

1. **What it is** — personal-finance viewer for Up Bank, built on the Up Bank API. Blazor WASM + MudBlazor, .NET 10. Static site on GitHub Pages.
2. **Hard constraints** — copy the WASM bullet list: no server/proxy; no APIs throwing `PlatformNotSupportedException` in browser (raw sockets, threads, files, custom `HttpClientHandler`); use `HttpClient`/fetch; external APIs must allow browser CORS; API key in localStorage ("remember me") or sessionStorage; all data stays in browser.
3. **Commands** — `dotnet build`, `dotnet test`, `dotnet run --project Updog.WebApp` (check `Properties/launchSettings.json` for URL), `dotnet publish Updog.WebApp -o out`.
4. **Deploy** — `.github/workflows/build-test-deploy.yml`: restore → build → test → publish → rewrite `<base href>` in `out/wwwroot/index.html` → deploy (main only). Don't hardcode absolute paths; app is served under a sub-path.
5. **Project map** — `Updog.Core` (API client, models, data-source abstraction, pure logic; no Blazor deps), `Updog.WebApp` (`Components/`, `Layout/`, `Pages/`, `Services/`, `wwwroot/`). One line per folder. Update after Task 7.
6. **Data flow** — `AppState` (cascading) owns login + `DataSource`. Pages inherit `AuthenticatedPageBase` and override `OnAuthenticatedInitializedAsync(ct)`. Read data via `AppState.DataSource` (cache → `FetchingDataSource` backfills from API). Caches are gzip+base64 in localStorage via `ResourceCacheService<T>`.
7. **Conventions** — razor markup in `.razor`, logic in `.razor.cs` partial; pass `CancellationToken` through; culture is en-AU (set in `Program.cs`); money via `MoneyObject` (cents/`long`), don't use `double` for money; constants not magic strings; SonarAnalyzer is on — keep build warning-free.
8. **How to add a page** — checklist: create `Pages/X.razor` + `.razor.cs` inheriting `AuthenticatedPageBase`, add `@page` route, add nav link in `Layout/MainLayout.razor`, put calculations in `Updog.Core` with tests.
9. **Don'ts** — don't add server code/packages; don't call `UpBankApiClient` from pages (after Task 4); don't log/persist the API key elsewhere.

`README.md`: short human-facing version (what, run locally, deploy, privacy note).

## Task 2 — Add test project [Haiku]

- `dotnet new xunit -n Updog.Core.Tests`, add to `Updog.sln`, reference `Updog.Core`. Target `net10.0`.
- Seed tests for existing pure code: `DateTimeExtensions`, `TransactionResourceExtensions.IsInternal`, `RawJsonCapturingConverter` (round-trip a sample Up API JSON payload), `MoneyObject` parsing.
- Add a `TestData/` builder (e.g. `TransactionBuilder`) to create `TransactionResource`s tersely — later tasks need it.
- CI already runs `dotnet test`; confirm it now executes tests.

## Task 3 — Centralise constants [Haiku]

- In `Updog.Core`, add `UpConstants` (or small static classes): `AccountTypes.HomeLoan = "HOME_LOAN"`, `TransactionStatus.Held/Settled`, transaction-type `"Salary"`.
- In `Updog.WebApp`, add `StorageKeys` static class: `ApiKey`, cache keys (`transactions`, `accounts`, `categories`, `tags`), coverage keys (move from `FetchingDataSource`).
- Replace all literal usages (grep `"HOME_LOAN"`, `"SETTLED"`, `"HELD"`, `"api-key"`, etc.). No behaviour change.
- Optional: add `AccountResource.IsHomeLoan` / `TransactionResource.IsSettled` extension helpers.

## Task 4 — Make all pages read via `IUpBankDataSource` [Sonnet]

- Replace `AppState.UpBankApiClient` usages in pages with `AppState.DataSource` calls (`GetAccountsAsync`, `GetTransactionsAsync`, etc.). Home-loan account id should come from cached accounts — consider adding `AppState.HomeLoanAccountId` (computed once on load/refresh) and replacing `UserHasHomeLoanAccount` with `HomeLoanAccountId is not null`.
- Exceptions to evaluate (keep live API only if genuinely needed, and add a one-line comment why): `Pages/Transactions.razor.cs` (server-side paging/"load more"), `Pages/Debug/*` (`forceRefresh` raw view), `HomeLoan` if it needs data not in the cache.
- If a needed query is missing from `IUpBankDataSource`, add it there and implement in `CachedUpBankDataSource` + `FetchingDataSource`.
- Manually verify each page loads with a cached session.

## Task 5 — Slim `AppState`; extract sync logic [Sonnet]

- Move `FullRefreshAsync`, `PartialRefreshAsync`, `TryLoadFromCacheAsync` into a plain C# service `Services/DataSyncService.cs` (no Blazor component dependency; takes client, caches, localStorage). `AppState` keeps auth/session state and delegates; status updates via an `Action<string?>`/`IProgress<string?>` callback.
- Deduplicate the accounts/categories/tags fetch block shared by full + partial refresh.
- Move the partial-refresh merge algorithm (stop at stable settled cache / oldest HELD) and `FetchingDataSource.MergeWithCache` into pure static functions in `Updog.Core` (e.g. `TransactionMerge`) and unit-test them (HELD→SETTLED transition, duplicate ids, empty cache).
- Optional: collapse `LocalStorageService`/`SessionStorageService` into one `BrowserStorageService` parameterised by `"localStorage"`/`"sessionStorage"` (keep two registrations or a small factory).

## Task 6 — Extract insights calculations into `Updog.Core` [Sonnet, one page per session]

For each of `InsightsSalary`, `InsightsSpending`, `InsightsTotalBalance`, `HomeLoan`:

- Create `Updog.Core/Insights/<Name>Calculator.cs` (static/pure): input = transactions/accounts/categories + options; output = plain records (e.g. `SalaryPeriodInsights`, `SpendSummary`, `InOutSummary`). No MudBlazor types — map to `ChartSeries`/`SankeyEdge` in the page.
- Page code-behind keeps only: loading data, UI state, mapping results to chart options. Target < ~250 lines per code-behind.
- Add unit tests covering the main paths (e.g. salary-period detection, proportional share rounding, category bucketing, internal-transfer exclusion).
- Do `InsightsSalary` first (largest, marked `[wip]` in git history — confirm with owner before changing behaviour).

## Task 7 — Folder restructure [Haiku]

Proposed `Updog.WebApp` layout (move files, update namespaces + `_Imports.razor`; routes unchanged):

```
Updog.WebApp/
  Components/            shared UI (ConfirmDialog, EnsureAuthenticated, AuthenticatedPageBase)
  State/                 AppState
  Layout/
  Pages/
    Auth/                Login, GetStarted
    Insights/            Salary, Spending, TotalBalance (+ InsightsTimeframe.cs)
    Accounts/            Accounts, HomeLoan
    Transactions/
    Settings/            DataManagement, About
    Debug/               (as-is)
  Services/
    Storage/             Local/Session storage, ResourceCacheService
    Data/                CachedUpBankDataSource, FetchingDataSource, DataSyncService
```

`Updog.Core`: `Api/` (UpBankApiClient), `Models/`, `Data/` (IUpBankDataSource, LiveUpBankDataSource), `Insights/`, `Extensions/`. Use `git mv`. Update `AGENTS.md` project map.

## Task 8 — Tooling guardrails [Haiku]

- Add `.editorconfig` (4-space C#, file-scoped namespaces, `var` preferences matching current code). Run `dotnet format` once in its own commit.
- In `Directory.build.props`: `<TreatWarningsAsErrors>` when `$(ContinuousIntegrationBuild)` is true; move `<Nullable>`/`<ImplicitUsings>` here (remove from csprojs).
- CI: add `dotnet format --verify-no-changes` step.
- Investigate/remove `Microsoft.AspNetCore.Http.Abstractions` (replace with `System.Web.HttpUtility`/manual query building if only used for query strings). Must stay WASM-safe.

## Task 9 (optional) — Area docs / skills [Haiku]

- `docs/up-api.md`: Up API quirks used here (pagination via `links.next`, filters, HELD vs SETTLED, round-ups, internal transfers / home-loan exclusion), link to https://developer.up.com.au.
- `.github/skills/add-insights-page/SKILL.md` (or AGENTS.md section): step-by-step recipe referencing the calculator + test pattern from Task 6.

---

## Out of scope / don't do

- Don't introduce a backend, Fluxor/Redux-style state libs, or bUnit UI tests yet (pure-logic tests give most value per effort).
- Don't change routes or localStorage key values (would wipe users' caches / break bookmarks).
