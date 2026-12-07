# Up Bank MCP server

**Research/testing/verification only. Not a feature of updog.** Never add it as a dependency, runtime data source, or anything the web app calls. The app stays a static WASM app on the public REST API (see [up-api.md](up-api.md)). Use the MCP server to learn how Up behaves, then reverse-engineer the capability from the REST API if updog needs it.

Everything it returns (and the REST API too) is **one individual's personal data**. It may not represent all possible states/capabilities: stay defensive, don't generalise from it. Don't copy real transactions, balances, merchants, IDs or account details into the repo, tests, fixtures, commits or docs; summarise or anonymise. Record only generalised behaviour in `up-api.md`.

## Connection
- Endpoint `https://mcp.up.com.au/mcp` (MCP over HTTP). MCP server id `up-bank`; client tool prefix `up-bank-`.
- Auth: OAuth 2.0 via `https://auth.api.up.com.au` (auth code + PKCE S256, dynamic client registration, client ID metadata documents, token exchange, refresh tokens). Scopes `mcp:tools offline_access`. Unauthenticated requests get 401 with a Bearer challenge. The user must authorise the client; don't try to work around this.
- **Read-only.** 15 tools, all ping/get/list. Nothing transfers, pays, recategorises, tags or edits.

## Tools
| Area | Tool | Notes |
|---|---|---|
| Connectivity | `ping` | Verify auth/connectivity. |
| Accounts | `list_accounts` | `filterAccountType` (TRANSACTIONAL\|SAVER\|HOME_LOAN), `filterOwnershipType` (INDIVIDUAL\|JOINT), `pageSize` (default 20, max 1000), `pageAfter`/`pageBefore`. |
| | `get_account` | `accountId` (UUID). Attributes + balances. |
| Transactions | `list_transactions` | All accounts. `filterStatus` (HELD\|SETTLED), `since`/`filterSince`, `until`/`filterUntil` (RFC 3339), `filterCategory` (slug, case-sensitive), `filterTag`, paging. |
| | `list_account_transactions` | `accountId` + same filters, one account. |
| | `get_transaction` | `transactionId` (UUID). |
| Spending analytics | `get_spending_breakdown` | `accountId`, `groupBy` (PARENT_CATEGORY\|CATEGORY\|MERCHANT), `rangePreset`, `limit` (default 10, max 100), `filterCategory`, `filterMerchant` (UUID) xor `filterMerchantName` (min 3 chars; `filterNameMatchType` EXACT default\|PARTIAL). |
| | `get_spending_timeseries` | `accountId`, `bucket` (DAY\|WEEK\|MONTH\|QUARTER\|YEAR), `rangePreset`, same category/merchant filters. |
| Categories | `list_categories` | Optional `filterParentId` (slug). |
| | `get_category` | `categoryId` (slug). |
| Tags | `list_tags` | `pageSize` (default 100, max 200), paging. |
| Savers | `list_savers` | `pageSize` (default 20, max 1000), paging. Active Savers + product details. |
| | `get_saver` | `saverId` (UUID). Product details; `relationships.account` links the account. |
| Product reference (public) | `get_product_guide` | `guide`: `accounts_and_savings`\|`home_loans`\|`money_management`\|`trust_and_safety`; also hyphenated (`home-loans`) and `up://` URIs (`up://products/home-loans`, `up://guidance/trust-and-safety`). Official docs on mechanics, eligibility, rate calculation, compliance. |
| | `get_product_rates` | `product`: all (default)\|savings\|home_loans. Current public advertised rates only, not customer-specific. |

Spending analytics: `accountId`, `rangePreset`, and `groupBy` (breakdown) or `bucket` (timeseries) are required. `rangePreset`: LAST_7_DAYS\|LAST_30_DAYS\|LAST_3_MONTHS\|LAST_6_MONTHS\|LAST_12_MONTHS\|YEAR_TO_DATE\|CUSTOM. `CUSTOM` requires `rangeSince` + `rangeUntil` (RFC 3339, max span 2 years) and is forbidden with other presets.

## Data notes
- Accounts, transactions, Savers: UUIDs. Categories: case-sensitive slugs.
- Pagination: `pageAfter`/`pageBefore` cursors from the response `pagination` object. Treat as opaque, but they encode the REST query, so reuse the same filters and `pageSize` (a changed `pageSize` errors). Verified: `pageBefore` from page 2 returns page 1.
- JSON:API-style: `data[]` with `id`, `type`, `attributes`, `relationships`.
- Errors are text: `MCP server 'up-bank': The protected <tool> API request failed: <message>`. Messages cite REST params (e.g. `filter[since]`).
- Money: `balance.value` is an AUD decimal string; `valueInBaseUnits` is integer cents.
- Dates: RFC 3339 with offset, e.g. `2026-01-01T00:00:00+11:00`. Status: `HELD` (pending) or `SETTLED`.
- Transactions: HELD has `settledAt` and `transactionType` set to null. `holdInfo` is set on HELD and on transactions that were ever HELD, so it is not null only while HELD. Transfers: `transferAccount` set (types `Transfer`, `Scheduled Transfer`, `Redraw`) and `category` null; `Transfer` can also lack `transferAccount` (e.g. closed savers). Most `isCategorizable: false` transactions are these. Extras: `roundUp`, `cashback`, `foreignAmount`, `cardPurchaseMethod` (don't record the card suffix), `tags`, `deepLinkURL`.
- Breakdown: items `{id, label, amount, transactionCount, percentage}`, plus `totals` (`amount`, `transactionCount`, `itemCount`) covering the whole range even when `limit` truncates. Synthetic item ids: `uncategorized` (category/parent groupings) and `unknown_merchant` (MERCHANT grouping); transfers land in both. `filterCategory` accepts a parent or child slug (parent includes its children).
- Timeseries: `series[]` of `{periodStart, periodEnd, label, amount, transactionCount}`. Buckets are calendar-aligned and labelled as whole periods (WEEK = Monday–Sunday, so the first/last may extend past the range); only transactions inside the range are counted. `totals.averagePerBucket`.
- **What "spending" means** (verified: 23 monthly buckets, a custom-range parent breakdown and a recent window matched the REST export `up-data/transactions.json` exactly, in cents and counts): every transaction with a negative `amount`, per account, bucketed by `createdAt` (not `settledAt`), HELD included, nothing netted (refunds/credits ignored), and **transfers included** (types `Transfer`, `Scheduled Transfer`; they can be most of the total). updog's `SpendingInsightsCalculator` drops internal transactions (`IsInternal`: transfers, scheduled transfers, interest, round-ups; home loan special-cased), is month-bucketed in local time across all accounts, and so will not equal MCP totals. To cross-check, subtract transfers from the MCP figures (or recompute from the export), and compare per account.
- Preset windows are rolling: `LAST_7_DAYS` ran from 01:00 to 00:59:59 the next day at `+11:00`, i.e. midnight at a fixed `+10:00`. Pass `CUSTOM` with an explicit offset when exact boundaries matter.
- Savers and spending analytics are also in the REST spec (snapshot 21 paths, Dec 2026). Documented in [up-api.md](up-api.md) ("Savers", "Spending endpoints"). The REST spending endpoints use the same rule (checked against per-month sums). Product tools (`get_product_guide`, `get_product_rates`) remain MCP-only. The app still computes spending itself in `Updog.Core/Insights/SpendingInsightsCalculator.cs`, because these endpoints count transfers as spend. Use the analytics to cross-check results.

## Useful for
- Checking what a field/status/transaction type actually looks like in real data before writing code against it (then confirm with `node scripts/fetch-up-data.mjs`).
- Cross-checking updog's calculations (spending by category/merchant, monthly totals, balances) against Up's own numbers.
- Reading product guides/rates to understand savers, round-ups, home loan interest rules.

## Gotchas
- Filters: unknown category slug → 404 error; unknown tag → empty success. Category/tag matching is case-sensitive. Date filters need full RFC 3339 with time and offset (date-only `since` → 400).
- `filterMerchant` and `filterMerchantName` together → error. `EXACT` name match misses non-exact names; use `PARTIAL`.
- `limit` must be 1–100. Custom spending range: `rangeUntil` before `rangeSince` → error; span max 2 years.
- Max `pageSize` on the REST API is 1000 (verified Dec 2026 on accounts, tags, transactions, account transactions, savers; 1001 → 400). The MCP caps (`list_tags` 200, `list_savers` 1000) may differ, so check each tool's own limit before relying on it.
- Essentials rate set reports `conditions: NOT_VERIFIED`; say conditions are unverified.
- Rates are public advertised rates only (no loan-specific rates, qualification or forecasts), effective-dated (check `effectiveFrom`). Don't hardcode them.
- `trust_and_safety` guide response rules: general information, not personal financial advice. Grow/Flow Saver: state `min_bonus_purchases` and whether withdrawals/transfers affect the rate. Home loans: pair each comparison rate with its annual rate, include the comparison-rate disclosure, no repayment estimates. If a rate set is unavailable, report its `reason`; don't fetch the rate URL to bypass it.
- Responses are one user's personal data. A missing case doesn't mean it can't occur.
