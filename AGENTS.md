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
node scripts/fetch-up-data.mjs   # export all Up data to up-data/ (git-ignored)
node --test "scripts/demo/*.test.mjs"   # tests for the synthetic demo data (capture.mjs also needs `npm install` in scripts/demo once)
node --test "scripts/pwa/*.test.mjs"    # static PWA checks (manifest, icons, routes, theme colours, SW wiring); no browser or build
dotnet publish Updog.WebApp -o out && node scripts/pwa/verify.mjs   # PWA behaviour in Edge: SW cache, installability, offline start, update flow (needs `npm install` in scripts/demo once)
```

CI/deploy: `.github/workflows/build-test-deploy.yml` — restore → build → `dotnet test` → `node --test "scripts/pwa/*.test.mjs"` → publish → rewrite `<base href>` in `out/wwwroot/index.html` → fill the `__SITE_URL__` og:image placeholder (absolute, from `configure-pages`) and copy `docs/images/social-preview.png` plus the install-dialog screenshots (`screenshots/` from `docs/images/accounts-dark-*.png`, referenced by the manifest) into `out/wwwroot` → deploy (only on `main`). The site is served under a sub-path, so never hardcode absolute URLs/paths (use relative ones); `og:image` is the one exception because scrapers need an absolute URL, so it stays a placeholder in source.

## Project map

- `Updog.Core/` — no Blazor dependencies.
  - `Api/` — `UpBankApiClient`: HTTP client for the Up API (paging, filters, JSON options).
  - `Data/` — `IUpBankDataSource`, `LiveUpBankDataSource` (data-source abstraction); `TransactionMerge` (pure partial-refresh stop rules and transaction merge ordering, unit-tested).
  - `UpConstants.cs` — Up API value constants (`AccountTypes`, `TransactionStatuses`, `TransactionTypes`, `SaverTypes`, `MaybuyStatuses`, `InstallmentFrequencies`, `EssentialsSaverStates`, `AutomatedSavingsMethods`, `AccountStatuses`, `PageSizes`).
  - `Insights/` — pure insights calculators returning plain records (no MudBlazor types; pages map results to charts). `SalaryInsightsCalculator` (salary periods + Sankey edges), `SpendingInsightsCalculator` (account selection + per-account-type spend rules, filters, category buckets, monthly totals, optional current-month exclusion), `TotalBalanceInsightsCalculator` (in/out totals, balance-over-time series) and `HomeLoanInsightsCalculator` (drawdown/repayment/interest totals, balance + interest series), all unit-tested, plus `InsightsTimeframe` (timeframe presets → since/until window; pages resolve `now` once and pass it to both it and the calculators).
  - `Models/` — API resource models (`TransactionResource`, `AccountResource`, `SaverResource`, `MoneyObject`, ...).
  - `Extensions/` — helpers.
- `Updog.WebApp/`
  - `Program.cs` — DI registration, en-AU culture.
  - `Components/` — `AuthenticatedPageBase`, `EnsureAuthenticated`, shared dialogs; shared transaction rendering: `TransactionList` (page-at-a-time, optional day grouping) → `TransactionItem` (Default/Compact via `TransactionViewStyle`; click a row for detail), `TransactionViewToggle` (Compact/Group-by-day switches, persisted under `StorageKeys.TransactionView`), `TransactionLookups` (category/account lookups), `TransactionAvatar` (bucket-tinted initial, or `TransactionIcons` icon for money-movement types). Row styles are the `.txn-*` rules in `wwwroot/css/app.css`. Use these for any transaction listing; pure display helpers live in `Updog.Core/Models/TransactionDisplay.cs`. Page chrome and summaries use `PageHeader` (every page's title), `Panel` (titled region, boxed or flat) and `StatStrip`/`Stat` (headline figures), `LoadingSkeleton` (page loading state; no bare progress bars) and `ChartStyle.TimeSeries()` (shared line-chart options); pure helpers `MoneyDisplay`, `TextDisplay`, `AccountGrouping` (Accounts page kinds, in order: Spending, Essentials, Savers, Maybuys, Home loan, and saver order) and `SaverDisplay` (saver product labels, goal progress, flags, account-to-saver join), `EmojiShortcodes` (`:ice_cube:` → emoji for a saver's `iconType`) are in `Updog.Core/Models/`. Don't use `MudPaper` + headings for new pages. For any new or reworked data-presentation UI, follow [docs/design-language.md](docs/design-language.md).
  - `State/` — `AppState` (cascading; auth/session state, `HomeLoanAccountId`; delegates data loading to `DataSyncService`).
  - `Layout/` — `MainLayout` (nav menu, theme toggle, logout).
  - `Pages/` — routable pages (`.razor` markup + `.razor.cs` code-behind), grouped by area: `Home`/`NotFound` at root; `Auth/` (Login, GetStarted); `Insights/` (Salary, Spending, TotalBalance); `Accounts/` (Accounts, HomeLoan); `Transactions/`; `Settings/` (DataManagement, About); `Debug/` = raw resource viewers.
  - Namespaces do not follow folders: all `Pages/*` (except `Debug/`) are `Updog.WebApp.Pages`, `State/AppState` is `Updog.WebApp.Components`, `Services/*` is `Updog.WebApp.Services`. Razor files in subfolders need `@namespace` to match.
  - `Services/Storage/` — browser storage wrappers (`BrowserStorageService` base; `LocalStorageService`/`SessionStorageService`), `ResourceCacheService<T>` (gzip+base64 in localStorage).
  - `Services/Data/` — `DataSyncService` (plain class: `TryLoadFromCacheAsync`/`FullRefreshAsync`/`PartialRefreshAsync`, reports progress via `Action<string?>`), `CachedUpBankDataSource`, `FetchingDataSource` (backfills older transactions from the API when a request exceeds cached coverage).
  - `Services/ClipboardService.cs` — clipboard access.
  - `Services/PwaService.cs` — bridge to `wwwroot/js/app.js` (`window.updogPwa`): install prompt, pending-update state, browser theme colour. Used by `MainLayout` (install button, "new version" snackbar) and `Components/InstallPanel` (About page).
  - `wwwroot/` — static assets, `index.html`, `404.html` (GitHub Pages SPA fallback), PWA bits: `manifest.webmanifest` (relative `start_url`/`scope`/shortcut URLs), icons (`icon.svg` source; `icon-*.png`, `icon-maskable-512.png`, `apple-touch-icon.png` rendered by `node scripts/generate-icons.mjs`), `service-worker.js` (dev no-op) / `service-worker.published.js` (app-shell offline cache; swapped in on publish; only answers GETs under its own base URL so the Up API always hits the network; a new version waits until the page posts `SKIP_WAITING`). `js/app.js` registers it (fingerprinted in `index.html` as `js/app#[.{fingerprint}].js` so Pages' 10-minute cache can't pair a stale copy with a new Blazor build). Keep URLs relative so the sub-path deploy works. Offline start relies on `AppState` keeping the key when the ping fails with `HttpRequestException` (only a rejected key logs out).
- `scripts/` — standalone Node utilities, not part of the web app. `fetch-up-data.mjs` exports all accounts/savers/transactions/categories/tags (every page) as JSON plus quicktype schemas; `generate-emoji-shortcodes.mjs` regenerates `Updog.Core/Models/emoji-shortcodes.txt`; `generate-icons.mjs` renders the PWA PNG icons from `Updog.WebApp/wwwroot/icon.svg` (needs `npm install` in `scripts/demo` once).
  - `scripts/pwa/` — `pwa.test.mjs` (static PWA invariants) and `verify.mjs` (browser check of a published build); see the PWA section.
  - `scripts/demo/` — synthetic data and screenshots; never ships and never touches real data. `fixtures.mjs` generates invented JSON:API payloads (datasets `showcase`, a tidy user for README images, and `gallery`, showcase plus every account kind/state the Accounts page supports; the tests check it still covers every value in `UpConstants.cs`), `mockApi.mjs` answers Up API requests from them (paging, filters), and `capture.mjs` drives the **unmodified** app in Edge via Playwright, intercepting `api.up.com.au` and aborting any other host (web-font hosts excepted). Use it to eyeball UI cases real data lacks: run the app (`dotnet run --project Updog.WebApp --no-launch-profile --urls http://localhost:5186`), then `node scripts/demo/capture.mjs --dataset gallery --pages accounts --full-page` (writes git-ignored `demo-out/`). README images: `node scripts/demo/readme-images.mjs` regenerates everything in `docs/images` (starts the app itself unless `--url`; needs `npm install` in `scripts/demo` once). It runs `capture.mjs --dataset showcase --theme dark --out docs/images` (desktop `--height 960`; mobile `--height 700 --pages accounts,transactions,total-balance,home-loan`) then `social.mjs`, which composes the 1280x640 `social-preview.png` (upload it manually under GitHub repo Settings → Social preview) and the 1280x400 `banner.png` (README header). The salary page is left out of the default page set (its Sankey chart is unreliable for now; use `--pages salary`). Keep all data invented: no real names, amounts or ids.

## Data flow

1. `AppState` validates the API key (`PingAsync`), then loads accounts/savers/transactions/categories/tags from caches or via `FullRefreshAsync`/`PartialRefreshAsync`; `AppState` delegates these to `DataSyncService` (created per login) and then updates `DataIsLoaded`/`HomeLoanAccountId`.
2. Pages inherit `AuthenticatedPageBase`, override `OnAuthenticatedInitializedAsync(CancellationToken ct)`, and use `DisposalToken` for cancellation.
3. App data requests send `filter[accountStatus]=CURRENT` (other savers' history on a reused account is excluded; see docs/up-api.md "Saver lifecycles"). `/savers` takes no filter and already returns current lifecycles. Caches are only used when the `cache-account-status` marker is `CURRENT`.
4. Read data via `AppState.DataSource` (`IUpBankDataSource`); do not call `AppState.UpBankApiClient` from pages. Exceptions (each commented in code): `Pages/Transactions/Transactions` (server-side paging via API page links) and `Pages/Debug/*` (raw viewers with `forceRefresh`). Use `AppState.HomeLoanAccountId` (null = no home loan) rather than re-fetching accounts; use `AccountResourceExtensions.FindHomeLoanAccountId` when you already hold accounts.

## Conventions

- Markup in `.razor`; logic in the `.razor.cs` partial class.
- Pass `CancellationToken` through all async calls.
- Money: use `MoneyObject` values / integer cents; never `double` for money.
- Use named constants rather than repeating strings like `"HOME_LOAN"`, `"SETTLED"`, `"HELD"`, `"api-key"`.
- Home-loan accounts and internal transfers are excluded from spending/income insights (see `TransactionResourceExtensions.IsInternal`).
- Read [docs/up-api.md](docs/up-api.md) before touching anything that interprets Up data. Key traps: a transfer is two transactions; `transferAccount` is null for closed savers and the 2Up partner, so internal-ness comes from `transactionType`; `roundUp` is deducted from the balance but is not a transaction (use `BalanceChangeCents` to reconcile to a balance); bucket days in local time; dedupe by `id` only. The official OpenAPI spec is checked in as [docs/up-openapi.json](docs/up-openapi.json) (source of truth: https://github.com/up-banking/api).
- Verify claims about Up behaviour against a real export (`node scripts/fetch-up-data.mjs`, then query `up-data/*.json`; the transactions file can and will be very large, so summarise rather than print it). The export is a single user's data, so absence of a case there doesn't mean it can't occur for other users: stay defensive.
- Keep [docs/up-api.md](docs/up-api.md) current. When your work reveals how Up data behaves (a quirk, pattern, field meaning, transaction type, edge case or invariant), update the doc in the same change, if and as necessary, so future sessions don't re-discover it:
  - Search the doc first and extend the matching section; don't duplicate existing notes.
  - Replace or remove any claim that new evidence contradicts; don't leave conflicting notes.
  - Say whether it came from the single-user sample or from Up's official docs; mark anything unconfirmed `[unverified]`.
  - Use placeholders (`$partner`, `<account>`), never real amounts, names, IDs or other personal data.
  - Mention doc changes in your final summary.
- An Up Bank MCP server (`up-bank-*` tools, read-only) may be available. It is **not part of updog**: use it only for research, testing and verification, never as an app dependency or data source. Its data (like the REST API's) is one individual's personal info, so don't commit real values and don't generalise from it. Details: [docs/up-mcp.md](docs/up-mcp.md).
- SonarAnalyzer runs on build; keep new code free of new warnings. Nullable is enabled.
- Keep new pure calculation logic out of components where practical, so it can be unit tested.

## PWA (installable + offline app shell)

Files: see the `wwwroot/` and `PwaService` entries in the project map. Rules when touching any of them:

- **Relative URLs only** (manifest `id`/`start_url`/`scope`/icons/shortcuts, service-worker registration), because the site is served under a sub-path. `index.html` keeps `<base href="/" />`; CI rewrites it after publish, so the service worker derives its base from its own location.
- **The service worker caches the app shell only.** It answers GETs under its own base URL and nothing else, so the Up API (and web fonts) always go to the network and no user data lands in Cache Storage (logout does not clear it). Keep it that way.
- **Updates are user-driven.** A new worker waits; `PwaService`/`updogPwa` surface it as a "new version" snackbar and post `SKIP_WAITING` on Reload. Don't add an unconditional `skipWaiting()`, which swaps assets under a running session. The cache name comes from the `service-worker-assets.js` version, so any published change creates a new cache. Registration uses `updateViaCache: 'none'`: GitHub Pages sends `max-age=600`, and a stale cached assets manifest would give the waiting worker the old cache name, overwriting the running version's cache.
- A new static file type needs its extension in `offlineAssetsInclude` (`service-worker.published.js`), or it silently won't work offline.
- **Offline start**: only a rejected key logs out (`AppState.TryPingAsync`); with no network the key is kept and cached data is used. New data-loading code paths should expect `HttpRequestException`; pages don't yet handle it when a refresh or an older-transaction backfill is attempted offline.
- The theme colours (`#27272f` dark app bar, `#594AE2` light) live in `manifest.webmanifest`, `index.html`, `js/app.js` and `PwaService.cs`; change them together (the static test checks).
- Icons: edit `icon.svg` then `node scripts/generate-icons.mjs`. The manifest `shortcuts` must be real routes, and its `screenshots` come from `docs/images/accounts-dark-*.png` (copied by the deploy workflow; `sizes` must match the images). Renaming a route or regenerating the README images can break these, which `scripts/pwa/pwa.test.mjs` catches.
- Verify with `scripts/pwa/pwa.test.mjs` (static) and `scripts/pwa/verify.mjs` (published build in Edge). A real install prompt, iOS "Add to Home Screen" and the installed window can only be checked by hand on the deployed site. In dev, `service-worker.js` is a no-op, so offline behaviour only exists in published builds.

## Adding a page

1. Create `Pages/<Area>/Foo.razor` (+ `Foo.razor.cs`, `partial class Foo : AuthenticatedPageBase`, `namespace Updog.WebApp.Pages;`) with `@namespace Updog.WebApp.Pages` and an `@page "/foo"` route.
2. Load data in `OnAuthenticatedInitializedAsync` via `AppState.DataSource`.
3. Add a `MudNavLink` in `Layout/MainLayout.razor`, using `Disabled="@(!AppState.UserIsLoggedIn)"` like the others.
4. Verify with `dotnet build` and `dotnet test`.
