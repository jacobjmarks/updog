# Up API notes

Derived from code. Official docs: https://developer.up.com.au; spec snapshot in [up-openapi.json](up-openapi.json) (source: https://github.com/up-banking/api). `[unverified]` = not confirmed in code or Up docs. Up's read-only MCP server can help verify behaviour (research only, not an app feature): see [up-mcp.md](up-mcp.md).

## Access and auth
- Base URL `https://api.up.com.au`; all paths under `api/v1/` (`Updog.Core/Api/UpBankApiClient.cs`).
- Auth: `Authorization: Bearer <token>`, set once in the client's default headers.
- Key check: `GET api/v1/util/ping`; success status = valid key. Run on login and on startup when a key is stored (`AppState`).
- Key storage: localStorage `api-key` ("remember me") or sessionStorage. Never log or persist elsewhere.
- Browser-only: plain `new HttpClient()` under WASM (fetch). Requests go straight from the browser to api.up.com.au, no proxy, so Up must allow CORS. Preflight to `/savers` (Dec 2026) returned `access-control-allow-origin: *` and `access-control-allow-headers: authorization`, so the `Authorization` header passes. Other endpoints `[unverified]`.

## Endpoints used
| Client method | Path | Paged | Filters |
|---|---|---|---|
| `GetAccountsAsync` | `accounts` | yes | `filter[accountType]`, `filter[ownershipType]` (app only uses `HOME_LOAN`), `filter[accountStatus]` (`ALL` default, `CURRENT`) |
| `GetTransactionsAsync` | `transactions` | yes | `filter[since]`, `filter[until]`, `filter[status]`, `filter[category]`, `filter[tag]`, `filter[accountStatus]` |
| `GetTransactionsByAccountAsync` | `accounts/{id}/transactions` | yes | same as above |
| `GetCategoriesAsync` | `categories` | no (`{ data: [] }`) | `filter[parent]` |
| `GetTagsAsync` | `tags` | yes | none |
| `GetSaversAsync` | `savers` | yes | none (no `filter[accountStatus]`; the list is already current lifecycles) |

- App callers pass `since`/`until` for transactions and `filter[accountStatus]=CURRENT` on every data-loading call that accepts it (the Transactions page too; `savers` has no such filter). Status/category/tag filters are unused by callers found in code. `filter[accountStatus]` defaults to `ALL`; see [Saver lifecycles](#saver-lifecycles).
- Dates are sent as ISO-8601 (`DateTimeOffset.ToString("o")`).

Spec endpoints the client does **not** call yet (documented below):

| Path | Paged | Filters / params |
|---|---|---|
| `savers/{id}` | no | none (not called; the list has the same attributes) |
| `accounts/{id}/spending_timeseries` | no | `bucket`, `range[preset]` (+ `range[since]`/`range[until]` for `CUSTOM`), `filter[category]`, `filter[merchant]`, `filter[merchant.name]`, `filter[accountStatus]` |
| `accounts/{id}/spending_breakdown` | no | `groupBy`, `range[preset]` (+ dates for `CUSTOM`), `limit` (max 100), same filters as timeseries |

See [Spending endpoints](#spending-endpoints-not-used-by-the-app).

## OpenAPI specification
- [up-openapi.json](up-openapi.json): verbatim copy of `v1/openapi.json` (OpenAPI 3.0.3, 21 paths: accounts, attachments, categories, savers, spending, tags, transactions, webhooks, `util/ping`) from the official repo https://github.com/up-banking/api (MIT, © Up). **That repo is the source of truth**; the copy is a convenience snapshot for offline lookup (schemas, enums, required fields, example payloads).
- Snapshot: upstream commit `a70ca98cb05474d249bb7f235228c07b8c4dce17` (2026-12-06, the latest change to the file when copied). The previous snapshot was `7fc11add` (2024-08-06, 17 paths).
- Don't hand-edit it. Refresh with `curl.exe -sL -o docs/up-openapi.json https://raw.githubusercontent.com/up-banking/api/master/v1/openapi.json` and update the commit above.
- The spec says what Up documents, not what real data does: where it differs from observed behaviour, "Real-world behaviour" below wins. Product rates (`get_product_rates`, `get_product_guide`) exist only in the MCP server, see [up-mcp.md](up-mcp.md).

## Pagination
- Max `page[size]` is **1000** (Dec 2026 probes: accepted on `accounts`, `tags`, `transactions`, `accounts/{id}/transactions`, `savers`; `1001` → 400 `Invalid Parameter: page[size] must be an integer between 1 and 1000`). The spec states no maximum. `categories` is not paged.
- Speed: one 1000-row `transactions` page ≈ 5–6 s (≈1.4 MB JSON). The same 1000 rows as 10 × 100 ≈ 7 s. Bigger pages save requests and latency, not bytes.
- `scripts/fetch-up-data.mjs` requests 1000. The app's `GetAll*` extensions default to `page[size]=100` (`PageSizes.Default`); FullRefresh, accounts/savers/tags refresh and FetchingDataSource backfills pass `PageSizes.Max`. See [Caching](#caching-and-coverage) for which flows use them.
- First page via the filtered query, then follow `links.next` verbatim (absolute URL) until null. `links.prev` unused.
- `links.next` keeps `page[size]` and `filter[accountStatus]`: full `ALL` and `CURRENT` listings followed via `next` gave exactly the expected count difference. Other filters `[unverified]`.

## Resource shapes (`Updog.Core/Models`)
- `Resource`: `id`, `type`, plus `RawJson` (verbatim JSON captured by `RawJsonCapturingConverter`; used for cache round-trip). Unknown fields go to `ExtensionData`.
- `AccountResource.Attributes`: `displayName`, `accountType` (`TRANSACTIONAL`|`SAVER`|`HOME_LOAN`), `accountSubtype` (nullable; `SAVER` on every saver account, `null` on the others; spec enum `SAVER`|`MAYBUY`|`SAVE_UP_1000`|`ESSENTIALS`|`HOME_DEPOSIT`), `ownershipType` (`INDIVIDUAL`|`JOINT`), `balance`, `createdAt` (the first-open date under the default `ALL`, see [Saver lifecycles](#saver-lifecycles)).
- `AccountResource.Relationships`: `transactions`, and `saver` (saver accounts only; `data.id` is the saver's id, see [Savers](#savers)).
- `SaverResource` (`Updog.Core/Models/SaverResource.cs`): `attributes.saverType`, `ownershipType`, `balance`, `createdAt`, `saverInfo` (`SaverInfoObject`), and `maybuyInfo`/`saveUpInfo`/`essentialsInfo`/`homeDepositInfo`. `relationships.account.data.id` is the account id. Money is `MoneyObject`, `goalDate` is `DateOnly?`.
- `TransactionResource.Attributes`: `status` (`HELD`|`SETTLED`), `description`, `rawText`, `message`, `amount`, `foreignAmount`, `cardPurchaseMethod`, `roundUp`, `createdAt`, `settledAt`, `transactionType` (nullable), `note`, `isCategorizable`, `performingCustomer`. Also sent: `holdInfo`, `cashback`, and `deepLinkURL` (in the spec; `up://transaction/<opaque>` on every sampled transaction. It is an app-only scheme, so it opens the Up phone app and has no https fallback).
- `TransactionResource.Relationships`: `account`, `transferAccount`, `category`, `parentCategory`, `tags` (list; tag `id` is the label). `attachment` is sent but only kept in `ExtensionData`.
- `CategoryResource`: `attributes.name`, `relationships.parent`.
- `TagResource`: `id` is the label and unique key.
- `MoneyObject`: `currencyCode`, `value` (decimal string), `valueInBaseUnits` (`int64` in the spec; cents for AUD, so use `long`). Do arithmetic on base units, never `double`. Display via `ToDisplayString()`.
- Timestamps are `DateTimeOffset`. In-memory date filtering uses `createdAt`, not `settledAt`.
- Round-ups: `attributes.roundUp.amount` is a negative `MoneyObject` taken from the balance on top of the purchase `amount`, **without a transaction of its own**. Use `TransactionResourceExtensions.BalanceChangeCents` for anything that must reconcile to a balance. See "Real-world behaviour".

## HELD vs SETTLED
- Constants: `TransactionStatuses.Held` / `Settled` (`UpConstants.cs`).
- UI shows HELD rows with a "PENDING" caption (`Pages/Transactions/Transactions.razor`).
- `DataSyncService.PartialRefreshAsync` (rules in `TransactionMerge`) scans newest-first and stops when:
  - a fetched item is already cached **and** SETTLED (`hitStableCache`), or
  - an item is at or older than the oldest cached HELD (`pastOldestHeld`).
- Only SETTLED cache hits count as stable, so HELD items are re-fetched. Reason is inferred, not commented in code: pending amounts/status can change before settling.
- Merge: fetched items replace cached by `id`; cached items not returned are kept.

## Internal transfers and home loan (`TransactionResourceExtensions.IsInternal`)
"Internal" = money moving between the user's own accounts/savers, which is neither income nor spend. Checked in order; `homeLoanAccountId` may be null (the home-loan steps are skipped when it is):
1. `transferAccount == homeLoan` → **not** internal (a repayment into the loan is a real outflow from the user's money).
2. `account == homeLoan` → internal (the loan's own activity).
3. `transactionType` is `Interest`, `Transfer`, `Scheduled Transfer` or `Round Up` → internal.
4. otherwise → not internal.

- Transfers to/from closed savers carry **no** `transferAccount`, so internal-ness must come from `transactionType`, not from the transfer account.
- Callers: `InsightsSpending`, `InsightsSalary`, `InsightsTotalBalance`, `Debug/Transactions` (filter). `HomeLoanInsightsCalculator` works on the loan's own transactions and does not use it.
- **Spending page is per-account** (`SpendingInsightsCalculator.Spendable`). Transactional accounts use `IsInternal` as above. For a **saver**, `IsInternal` would drop everything (its legs are all transfers/covers), so instead money leaving the saver to anything except another saver counts as spend (a transfer/cover to the transactional account is how saver money is spent). Only `Interest`, `Round Up` and transfers whose `transferAccount` is another saver are ignored. Limitation: a move to a closed saver has no `transferAccount`, so it is counted as spend. Home loans aren't selectable. When several transactional accounts exist (e.g. Spending + 2Up Spending), "Both Spending accounts" (first option, and the default) merges them: transfers between them are `Transfer`-typed so both legs are dropped as internal.

## Real-world behaviour (verified against a full export)
**Single-user sample.** Everything in this section was observed in one person's export (one user, one partner via 2Up, one home loan, one set of habits and settings). It is evidence of how Up *can* behave, not a complete specification. Other users will have setups this data never exercised: no home loan or no 2Up, several home loans, other account types or ownership combinations, features the user never used (e.g. `cashback`, boosted round-ups, attachments, other transaction types or descriptions), different category/tag usage, or different currencies. Treat "never seen" as "unknown", not "doesn't happen", and keep code defensive: handle null/missing fields, unrecognised `transactionType` values and absent accounts. When you learn something new, or find a case that contradicts a claim here, update this doc and say whether it came from the sample or from Up's official docs.

Verified on a real export from `scripts/fetch-up-data.mjs` (9 accounts: 1 individual transactional, 1 joint "2Up" transactional, 6 joint savers, 1 home loan; ~12k transactions). `[unverified]` marks anything not confirmed by that data. To re-check a claim, run the fetch script (`up-data/` is git-ignored) and query the JSON with a throwaway Node script. Never commit exports or personal figures.

### Signs, ordering, time
- `amount` is signed: negative leaves the account, positive enters it. The home-loan balance is negative (amount owed); repayments are positive, interest/drawdowns negative.
- API and export are newest-first by `createdAt`. Many transactions share the exact same second, so never rely on strict ordering or on timestamps being unique.
- `createdAt` carries the local offset at the time (`+10:00` / `+11:00` for AEST/AEDT). Bucket days/months with `.LocalDateTime` consistently; `.DateTime` is the wall clock in the *transaction's* offset and can land on a different day.
- Genuinely identical transactions exist (same timestamp, amount, description, e.g. repeated direct debits) with different `id`s. Dedupe by `id` only, never by content.
- A transaction's `createdAt` is when it was made; `settledAt` follows after 0 seconds to several days for card purchases.

### HELD vs SETTLED
- HELD transactions (a handful at any time) have `transactionType: null`, `settledAt: null` and a `holdInfo` object, and can already carry a category. They are real balance movements: the account balance includes them.
- Settled card purchases keep `holdInfo` (the amount at hold time). It occasionally differs from the final `amount`; `amount` is authoritative.
- When a held purchase would overdraw the account, Up's auto-cover creates a positive `Cover from <saver>` transfer into it (see transfers).

### Transaction types
`transactionType` is a free-form string, not an enum. Seen: `Purchase`, `International Purchase`, `EFTPOS Purchase/Withdrawal/Deposit`, `ATM Cash Out`, `International ATM Cash Out`, `ATM Operator Fee`, `Direct Debit`, `Direct Credit`, `Payment`, `Payment Received`, `Pay Anyone`, `BPAY Payment`, `Osko Payment Received`, `PayTo Payment`, `Deposit`, `Bank@Post Deposit`, `Refund`, `Dividend`, `Bonus Payment`, `Salary`, `Interest`, `Transfer`, `Scheduled Transfer`, `Round Up`, `Drawdown`, `Lenders Mortgage Insurance`, `Redraw`, and `null`. `null` is mostly HELD transactions, but a settled transaction can also have no type, so don't treat null as "held": check `status`. Compare with the constants in `UpConstants.cs`; add a constant when code starts depending on a new value.
- `Salary` is always positive in the data and appears on the transactional account. Salary periods are built from it.
- Categorisation (`isCategorizable`): card/payment/deposit/refund/dividend types are categorisable and mostly categorised. `Transfer`, `Scheduled Transfer`, `Round Up`, `Interest`, `Bonus Payment`, `Drawdown`, `Lenders Mortgage Insurance` and `Redraw` are never categorisable. `Salary` is categorisable but was never categorised, so salary is always found by `transactionType`, not category. A categorisable transaction can still be uncategorised.

### Transfers
- A transfer between two accounts is **two transactions**, one per account, with opposite `amount`s, created within seconds of each other (a 6 s gap was seen). Each leg's `transferAccount` points at the other account **when that account is visible to the user**.
- `transferAccount` is `null` when the other side is not in the user's account list: a **closed saver/goal** (no longer returned by `/accounts`), or the **partner's own transactional account** (2Up, below). Roughly 15% of `Transfer`s in the export have no `transferAccount` and no counterpart leg anywhere in the data. So "internal" cannot be decided from `transferAccount`.
- Descriptions show the pattern: `Transfer to/from X`, `Cover to/from X` (auto-cover), `Forward to/from X`, `Undo Forward from X`, `Quick save transfer to X`, `Auto Transfer to/from X` (scheduled), `Saved to X`, `Saved Up`. `X` is a saver name or a `$username` (a person).
- `Scheduled Transfer`: recurring transfers. Seen into the home loan (the loan's leg reads `Repayment from <account>`, positive, with `transferAccount`) and to savers/goals (usually no `transferAccount`: closed goal).
- `Round Up` type: a separate small negative transfer into a saver/goal, no `transferAccount`. Rare and legacy in the data; **not** the same thing as the `roundUp` attribute below.
- `Redraw`: withdraws previously repaid money from the home loan. Two legs: the loan's (negative) and the destination account's (positive), both with `transferAccount`.
- `Interest`: monthly on the home loan (negative, uncategorised) and small positive amounts on interest-bearing savers.

### Round-ups (`attributes.roundUp`) and balance reconciliation
- Card-style transactions (`Purchase`, `International Purchase`, `EFTPOS …`, some `Direct Debit`) may carry `roundUp: { amount, boostPortion }`. `amount` is **negative** and is taken from the account balance **in addition to** the transaction's own `amount`. It is **not** listed as a separate transaction. `boostPortion` was always `null` in the data. Up documents `roundUp.amount` as including any boost `[unverified here]`.
- Therefore the true effect of a transaction on its account balance is `amount + roundUp.amount` (`TransactionResourceExtensions.BalanceChangeCents`).
- **Invariant (verified for every account):** `account.balance.valueInBaseUnits == Σ BalanceChangeCents` over all of that account's transactions, HELD included. Without the round-up term, the individual transactional account was off by exactly the sum of its round-ups. Use this as a sanity check when touching balance logic.
- Where the round-up money lands is not visible in the transaction list `[unverified]`. Treat it as saving, not spending: the Spending/Salary/In-Out calculations deliberately ignore `roundUp`; only the balance reconstruction uses it.
- `cashback` exists on the attributes but was `null` in all the data, so its effect on balances is `[unverified]`.

### Accounts and 2Up
- `accountType`: `TRANSACTIONAL`, `SAVER` (`accountSubtype: SAVER`), `HOME_LOAN`. `ownershipType`: `INDIVIDUAL` or `JOINT`. The home loan and all savers were `JOINT` in the export.
- **2Up** links two people. Each keeps their own `INDIVIDUAL` transactional account; shared accounts (the 2Up spending account and the 2Up savers, plus a joint home loan) are `JOINT` and visible to both. The partner's individual account is **never** visible through the user's API key.
- On joint accounts, `performingCustomer.displayName` (`$username`) says who acted; both people's transactions appear there. Partner transfers appear as `Cover to/from $partner` / `Forward from $partner` with `transferAccount: null` and no counterpart in the export. On the user's own individual account, `performingCustomer` is the user or null.
- Account lists only include open accounts; closed savers disappear but their transactions (with `transferAccount: null`) remain in other accounts' histories.
- The per-account endpoint (`/accounts/{id}/transactions`) returned exactly the same transactions as filtering the global list, so the global list is complete.

### Home loan
- Opening activity: a cluster of `Lenders Mortgage Insurance` and `Drawdown` transactions (negative) within minutes of each other. They represent the initial balance; later `Drawdown`s are ordinary balance increases.
- Then monthly `Interest` (negative) and repayments (positive `Scheduled Transfer` / `Transfer` with `transferAccount` = the paying account). The balance is the running sum.
- Interest, drawdown and LMI have no category.

### Categories and tags
- `/categories` is not paged: ~44 categories, 4 roots (`good-life`, `personal`, `home`, `transport`), every child has exactly one parent. Ids are slugs.
- A transaction's `relationships.parentCategory` always equals its category's `parent` (and is null for a root category / uncategorised). The Spending buckets and Sankey use this.
- Tags: `id` is the label (~30 tags, on ~2% of transactions). Tags are free-form; a transaction can have several.
- Other attributes: `rawText` is the bank/card statement text: set on card purchases and also on Direct Debit, Salary, Direct Credit, Osko/Payment Received, Deposit, Dividend (null for Transfer, Pay Anyone, BPAY, Round Up, Interest); often just repeats `description` (shown only when it differs). It reveals intermediaries (`Afterpay`, `PAYPAL`, `SQ *`, `Klarna*`, `GOOGLE*`) hiding the real merchant in `description`. `description` is the cleaned merchant/counterparty name; `message` and `note` are user-entered text and mostly null (`message` is common on Payment, Direct Credit, BPAY, Osko, Deposit); `foreignAmount` is set on foreign-currency card transactions (`amount` stays AUD); `cardPurchaseMethod.method` is one of `CARD_ON_FILE`, `CONTACTLESS`, `CARD_DETAILS`, `ECOMMERCE`, `CARD_PIN` (card transactions only; also on some Refunds, Bank@Post and ATM); `performingCustomer` is set on most transactions but only meaningful on joint accounts; `attachment` is rarely set. Held-transaction `holdInfo`, `cashback` were always null in the export (deepLinkURL is always set).

### Pitfalls checklist
1. Reconciling to a balance? Use `BalanceChangeCents`, include HELD, and include transfers with no `transferAccount`.
2. Classifying income/spend? Exclude internal movements by type (`IsInternal`), not by `transferAccount`.
3. Counting transfers? Each is two transactions; count one side or net them.
4. Bucketing by day/month? Use local time consistently.
5. Matching transactions? Use `id`; content is not unique.
6. Never assume the partner's account, closed savers or `cashback` data are present.
7. Saver history? Account `createdAt` and transactions can predate the current saver. The app sends `filter[accountStatus]=CURRENT` everywhere; only the Debug viewers show `ALL`.

## Savers
REST `savers` (spec: "all active Savers", paginated) is called by `GetSaversAsync`/`GetAllSaversAsync` and cached as `savers-cache` ([Caching](#caching-and-coverage)). `savers/{id}` is not called. Dec 2026 sample: 6 savers, all `SAVER` type, all `JOINT`.
- Models: `SaverResource` and its nested objects. Only `SAVER` is verified, so `maybuyInfo`/`saveUpInfo`/`essentialsInfo`/`homeDepositInfo` and all their fields are nullable (a null value otherwise fails the whole list). Enum values are strings with constants in `UpConstants.cs` (`SaverTypes`, `MaybuyStatuses`, `InstallmentFrequencies`, `EssentialsSaverStates`, `AutomatedSavingsMethods`).
- The list has exactly the same items as the `SAVER` accounts in `/accounts`. `page[size]` accepted up to 1000; no `filter[...]` params; the sample page had no `links.next`.
- `GET savers/{id}` returns the same attributes and relationships as the list item.
- `SaverResource`: `id`, `type`, `attributes`, `relationships`.
  - `attributes.saverType`: `SAVER`|`MAYBUY`|`SAVE_UP_1000`|`ESSENTIALS`|`HOME_DEPOSIT` (all `SAVER` in the sample).
  - `attributes.ownershipType`, `attributes.balance` (MoneyObject), `attributes.createdAt` (start of this saver's lifecycle).
  - `attributes.saverInfo`: `name`, `goalAmount` (MoneyObject|null), `goalDate` (date|null), `amountToReachGoal` (MoneyObject|null), `iconType`, `locked`, `roundUpsEnabled`, `autoTransferEnabled`, `autoTransferPaused`.
  - `attributes.maybuyInfo`, `saveUpInfo`, `essentialsInfo`, `homeDepositInfo`: type-specific; `null` for `SAVER`.
  - `relationships.account`: `data.type`, `data.id`, `links.related`.
- **Join:** saver `id` ≠ account `id` (6/6). `account.relationships.saver.data.id` == `saver.id` (6/6). `saver.relationships.account.data.id` == the account id (6/6). Join on those links, never on equal ids.
- Saver `balance` == account `balance` (6/6), so the account balance is the saver balance.
- Display order: the list is ordered oldest first to newest last (spec). The API has no custom order and does not expose hidden savers, so the mobile app's arrangement can't be matched. The Accounts page lists kinds as Spending, Essentials, Savers, Maybuys, Home loan (kind comes from `accountType` plus `accountSubtype`: Essentials and Maybuy are `SAVER` accounts, Save Up 1000 and Home Deposit stay under Savers; `AccountGrouping.KindOf`). Within the saver kinds the order is display-only: Save Up 1000 last, then the account's own before joint (2Up), then balance descending, then name (`AccountGrouping.SaverOrder`).
- `iconType` is a Slack-style emoji short name (sample: `:sunny:`, `:ice_cube:`, `:shopping_trolley:`). The sample's names all resolve in iamcal/emoji-data, so `EmojiShortcodes.Resolve` uses a table generated from it (`scripts/generate-emoji-shortcodes.mjs` → `Updog.Core/Models/emoji-shortcodes.txt`, MIT). Up's own icons (e.g. `:maybuy:`, sample value from the spec) are not Unicode emoji and resolve to null, so the page falls back to a Material icon. The account `displayName` also starts with the emoji (sample: `<emoji> <name>`); the page shows the name without it (`TextDisplay.SplitLeadingEmoji`) and prefers the resolved `iconType`. Fonts only draw emoji, they don't parse short names; the page uses the OS colour emoji font.
- Sample flags (counts, no values): goal set on 4/6 (`goalAmount` and `amountToReachGoal` non-null); `goalDate` null on 6/6; `locked`, `roundUpsEnabled` and `autoTransferPaused` false on 6/6; `autoTransferEnabled` true on 1/6.
- Closed savers: the spec says the list is "active" savers and closed accounts vanish from `/accounts`. The sample had no closed saver to test `[unverified]`.
- Built (Accounts page, `SaverDisplay`): goal progress, and locked / round-up / auto-transfer flags shown as icons. Goal maths per type, from the spec's field descriptions (`[unverified]` against real data except SAVER):
  - `SAVER`: goal `goalAmount`, remaining `amountToReachGoal`, saved = `balance`.
  - `HOME_DEPOSIT`: goal `depositAmount`, saved `totalSavings` (includes `externalSavings`), remaining `remainingGoalAmount`.
  - `MAYBUY`: goal `price`, remaining `remainingAmount` ("to reach the product price"), so saved = price − remaining.
  - `SAVE_UP_1000`: no goal; progress is `percentageComplete` read as a 0..1 proportion `[unverified]` (scale not stated), clamped.
  - `ESSENTIALS`: no goal; state, `minimumSavingsAmount`, and the dynamic/manual auto-transfer flags.

## Saver lifecycles
An account can outlive a saver. A saver's account keeps its id; a later saver on the same account gets a new saver id and its own `createdAt`, name and goal. Older transactions stay on the account. Observed in the sample (4 of 6 savers):
- Account `createdAt` (default `ALL`) is the first-open date. The saver `createdAt` is the current lifecycle start: the same day for 2 savers, 355–1,329 days later for 4.
- Transactions before the current lifecycle stay in the account history (16, 46 and 103 older transactions on three savers; 0 on the others).
- `filter[accountStatus]`:
  - `ALL` (default, same as omitting it): whole account history.
  - `CURRENT`: only the current lifecycle. Every returned transaction is at or after the saver `createdAt`, and the result is a subset of `ALL`.
- Effect by endpoint (sample):
  - `/accounts?filter[accountStatus]=CURRENT`: a saver's `createdAt` becomes its current lifecycle start. Balances unchanged. Non-saver accounts unchanged.
  - `/transactions`: `ALL` 12,120, `CURRENT` 11,955. The 165 difference equals the sum of the per-saver differences.
  - `/accounts/{id}/transactions`: same rule, per account.
  - Spending endpoints: totals change for savers with history (2-year window: 254 → 215 and 114 → 88 transactions on two savers). No change for transactional or home loan accounts.
- Verified live (Dec 2026, every account, single-user sample): balance == Σ `BalanceChangeCents` holds under both `ALL` and `CURRENT`; the previous-lifecycle transactions net to exactly 0 on each saver that has them (4 of 9 accounts differ in `createdAt`, 3 have previous-lifecycle transactions: types seen `Transfer`, `Interest`, `Scheduled Transfer`, `Pay Anyone`; none `HELD`). The app uses `CURRENT` everywhere, so another saver's history never appears; `ALL` is only for raw/debug views.

## Spending endpoints (not used by the app)
`GET accounts/{accountId}/spending_timeseries` and `GET accounts/{accountId}/spending_breakdown`. Probed Dec 2026. The summary below is enough to use them.

Parameters:
- Timeseries: `bucket` (`DAY`|`WEEK`|`MONTH`|`QUARTER`|`YEAR`) and `range[preset]`.
- Breakdown: `groupBy` (`PARENT_CATEGORY`|`CATEGORY`|`MERCHANT`), `range[preset]`, `limit` (max 100).
- Both: `filter[category]`, `filter[merchant]` (UUID) or `filter[merchant.name]` + `filter[merchant.name.matchType]`, `filter[accountStatus]` (default `ALL`).
- Presets: `LAST_7_DAYS`, `LAST_30_DAYS`, `LAST_3_MONTHS`, `LAST_6_MONTHS`, `LAST_12_MONTHS`, `YEAR_TO_DATE`, `CUSTOM`. `CUSTOM` needs both `range[since]` and `range[until]` (RFC 3339 with offset), span ≤ 2 years. `range[since]`/`range[until]` are rejected with any other preset.
- Rejections (400, `errors[0].detail`): missing `range`; `limit` > 100; since/until without `CUSTOM`; `CUSTOM` without both bounds; span > 2 years.

Response:
- Common: `currency`, `accountId`, `range` (`preset`, resolved inclusive `since`/`until`), echoed filters.
- Timeseries: `series[]` of `periodStart` / `periodEnd` (`YYYY-MM-DD` calendar dates, not instants), `label`, `amount` (MoneyObject), `transactionCount`. Plus `totals` (`amount`, `transactionCount`, `averagePerBucket`).
- Breakdown: `items[]` of `id`, `label`, `amount`, `transactionCount`, `percentage`. Plus `totals` (`amount`, `transactionCount`, `itemCount`), which cover all matching spend even when `limit` cuts the items. Synthetic ids `uncategorized` and `unknown_merchant`.
- Amounts are positive magnitudes. Empty periods appear with zero. Weeks start Monday, so edge weeks can extend past the range.

Semantics (verified, one transactional account, 7 monthly buckets):
- Periods are calendar months in the customer's local time. Up's count and cents matched a local sum over `createdAt` (negative `amount` only, HELD included, transfers included, refunds not netted) for every full month. A UTC split did not match. This is the same rule as [up-mcp.md](up-mcp.md) "What spending means".
- Presets resolve to fixed +10:00 midnights, not DST-aware: `since` = 00:00 of the start day, `until` = 23:59:59 of the last day.
- A partial first month is clipped by timestamp: a `CUSTOM` window starting 7 Jun counted only the 24 transactions from that date, matching our own count.

Decision: **not used for the Spending, Salary or In/Out pages.**
- Transfers count as spend (`Transfer`, `Scheduled Transfer`), and they are often most of the total. Our insights exclude internal movements (`IsInternal`), use a saver-specific rule and merge both Spending accounts. The endpoint can't express any of that.
- It is per account, capped at 2 years, and needs one request per account per view. The app already has the transactions cached, so it adds latency and a second source of truth.
- It could still cross-check our numbers (compare Up's periods against our raw sums). A Debug page for this was built and removed as not needed.

## Caching and coverage
localStorage keys (`Updog.WebApp/StorageKeys.cs`; cache entries stored as `<key>-cache`):
- `transactions-cache`, `accounts-cache`, `savers-cache`, `categories-cache`, `tags-cache`: gzip + base64 JSON array (`ResourceCacheService<T>`), writing `RawJson` verbatim. Timestamp in `<key>-cache-updated-at`. `savers-cache` is new: caches written before it existed have no entry.
- `transactions-coverage-from`: oldest date the global transaction cache covers.
- `transactions-coverage-by-account`: map of accountId → oldest covered date.
- `cache-account-status`: the `filter[accountStatus]` the caches were fetched with (value `CURRENT`). Written by FullRefresh. Absent or any other value (e.g. caches from before the switch to `CURRENT`) → caches are ignored.

Flows:
- **Startup/login**: `DataSyncService.TryLoadFromCacheAsync` returns false (leaving caches untouched) unless `cache-account-status` is `CURRENT`; it then loads all five caches if present (a missing `savers-cache` also returns false, so users with older caches re-fetch once via the GetStarted "Proceed" button). Otherwise data is not loaded; the user clicks "Proceed" on GetStarted to run `FullRefreshAsync` once.
- **FullRefresh**: transactions since now minus 12 months (no `until`) at `page[size]=1000` with `filter[accountStatus]=CURRENT`, then accounts (`CURRENT`), savers (`page[size]=1000`, no filter), categories, tags. Sets global coverage, clears per-account coverage, writes `cache-account-status`.
- **PartialRefresh**: no cached transactions → FullRefresh. Else newest-first fetch at `page[size]=100` (`CURRENT`) with the stop rules above (it usually stops on the first page), then full accounts (`CURRENT`)/savers/categories/tags. Coverage unchanged.
- **FetchingDataSource.GetTransactionsAsync**: if `since` is older than coverage, fetches only the gap `[since, coverageFrom)` via `filter[since]`/`filter[until]` at `page[size]=1000` with `filter[accountStatus]=CURRENT`, merges with dedupe by `id`, updates coverage. Account-scoped requests use that account's coverage, falling back to global. Results then come from memory (`CachedUpBankDataSource`, LINQ on `createdAt`).
- **Transactions page**: first page (and account-filtered first page) sent with `filter[accountStatus]=CURRENT`; "load more" follows `links.next`, which keeps the filter.
- **Debug viewers** (`Pages/Debug/*`): raw API output, left on the API default (`ALL`); they don't read the app caches.
- **Logout**: clears all five caches, `api-key`, both coverage keys and `cache-account-status`.
- `filter[until]` inclusive vs exclusive is `[unverified]`. Overlap is harmless because merge dedupes by id.

## CORS / WASM notes
- No custom `HttpClientHandler` or raw sockets (AGENTS.md constraint); keep to `HttpClient`.
- All calls are relative to the Up base URL; the app's own URLs must stay relative (sub-path hosting).
