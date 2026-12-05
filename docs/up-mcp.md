# Up Bank MCP server

**Research/testing/verification only. Not a feature of updog.** Never add it as a dependency, runtime data source, or anything the web app calls. The app stays a static WASM app on the public REST API (see [up-api.md](up-api.md)). Use the MCP server to learn how Up behaves, then reverse-engineer the capability from the REST API if updog needs it.

Everything it returns (and the REST API too) is **one individual's personal data**. It may not represent all possible states/capabilities: stay defensive, don't generalise from it. Don't copy real transactions, balances, merchants, IDs or account details into the repo, tests, fixtures, commits or docs; summarise or anonymise. Record only generalised behaviour in `up-api.md`.

## Connection
- Endpoint `https://mcp.up.com.au/mcp` (MCP over HTTP). MCP server id `up-bank`; client tool prefix `up-bank-`.
- Auth: OAuth 2.0 via `https://auth.api.up.com.au` (auth code + PKCE S256, dynamic client registration, refresh tokens). Scopes `mcp:tools offline_access`. Unauthenticated requests get 401 with a Bearer challenge. The user must authorise the client; don't try to work around this.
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
| | `get_saver` | `saverId` (UUID). |
| Product reference (public) | `get_product_guide` | `guide`: accounts_and_savings\|home_loans\|money_management\|trust_and_safety. Official docs on mechanics, eligibility, rate calculation, compliance. |
| | `get_product_rates` | `product`: all (default)\|savings\|home_loans. Current public advertised rates only, not customer-specific. |

Spending analytics: `accountId` and `rangePreset` required. `rangePreset`: LAST_7_DAYS\|LAST_30_DAYS\|LAST_3_MONTHS\|LAST_6_MONTHS\|LAST_12_MONTHS\|YEAR_TO_DATE\|CUSTOM. `CUSTOM` requires `rangeSince` + `rangeUntil` (RFC 3339, max span 2 years) and is forbidden with other presets.

## Data notes
- Accounts, transactions, Savers: UUIDs. Categories: case-sensitive slugs.
- Pagination: opaque `pageAfter`/`pageBefore` cursors from the response `pagination` object.
- JSON:API-style: `data[]` with `id`, `type`, `attributes`, `relationships`.
- Money: `balance.value` is an AUD decimal string; `valueInBaseUnits` is integer cents.
- Dates: RFC 3339 with offset, e.g. `2026-01-01T00:00:00+11:00`. Status: `HELD` (pending) or `SETTLED`.
- The spending analytics and product tools have no REST API equivalent (as far as known); updog computes spending itself from transactions in `SpendingInsightsCalculator`. The MCP analytics can be used as an independent check of those results.

## Useful for
- Checking what a field/status/transaction type actually looks like in real data before writing code against it (then confirm with `node scripts/fetch-up-data.mjs`).
- Cross-checking updog's calculations (spending by category/merchant, monthly totals, balances) against Up's own numbers.
- Reading product guides/rates to understand savers, round-ups, home loan interest rules.

## Gotchas
- Category/tag filters need existing slugs/names.
- Custom spending ranges max 2 years.
- Rates are public advertised rates only (no loan-specific rates, qualification or forecasts).
- Responses are for the signed-in user only; a missing case doesn't mean it can't occur.
