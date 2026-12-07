# Design language

Distilled from the transaction list (`TransactionList` / `TransactionItem` / `TransactionAvatar`, styles in `.txn-*` in `Updog.WebApp/wwwroot/css/app.css`) and since applied to every page except the Debug viewers. Use it when building or uplifting any other surface. MudBlazor still supplies the shell (layout, inputs, dialogs, charts); this governs how *data* is presented.

## Principles

1. **Content sets the hierarchy, not chrome.** Each item has one primary (what it is), one figure (how much), muted secondary text, and everything rare goes behind a click. No icons, borders or badges that repeat what the text already says.
2. **Colour is information.** One decorative channel, the rail/tint: the spending-bucket colour on transactions (rail, avatar tint, category text, matching the Spending charts), the account kind on accounts. Semantic colours are reserved: success = money in, warning = pending. Spent, out and remaining are never red; never use colour for ornament.
3. **Progressive disclosure.** Rows show what you need to recognise and compare; click for the rest (`aria-expanded`, a native `<button>`, no hover-only affordances). Absent data renders nothing, except where absence is meaningful ("Uncategorized", muted).
4. **Numbers are first-class.** Tabular figures, right-aligned, one amount column. Outgoing is unsigned (spending is the common case); only money in is `+` and green. Qualifiers (pending, foreign, round-up) sit directly under the amount they qualify.
5. **Density is the user's choice.** Same data in two layouts (Comfortable / Compact), toggled and persisted, never two different feature sets. Compact is an aligned ledger; comfortable is roomy cards.
6. **Responsive by folding, not hiding.** Columns that don't fit (time, category, account) move under the name rather than disappearing. Breakpoints: 1100px (drop account column), 600px (single column).
7. **Group, then summarise.** Group by a meaningful key (day) with a header carrying a summary (net total).
8. **Theme-aware by construction.** Derive colours from MudBlazor palette variables with `color-mix` (e.g. category text is the bucket colour mixed 55% into `--mud-palette-text-primary`), so dark/light both work and text keeps contrast. Hard-coded colours are only the bucket colours.
9. **Accessible by default.** Semantic elements (`article`, `button`, `dl`, `section`/`header`), visible `:focus-visible`, decorative bits `aria-hidden`.

## Mechanics to reuse

- **Shared tokens** live on `:root` in `app.css` as `--updog-*` (`muted`, `line`, `hover`, `radius`, `credit`, `pending`), all derived from MudBlazor palette variables. New surfaces read these; `.txn-list` aliases them as `--txn-*`. Add a token here rather than copying a `color-mix` into a second place.
- **Prefix classes** by component family (`.txn-*`, `.panel-*`, `.stat-*`, `.acct-*`, `.ledger`, `.page-*`); never add generic global classes.
- **Spacing**: rem-based, small steps (`.15 .35 .75 1.1rem`); 1px palette-derived lines; `.75rem` radius for cards; 3px (compact) / 4px (comfortable and account) rail. Stack page sections with `MudStack Spacing="5"`.
- **Type**: page title 1.6rem/600; panel/day heading .85rem/600; name 1rem/500, secondary .8rem muted, tertiary/flags .75rem; stat figures 1.35rem/600 (lead 1.6rem) with a .7rem uppercase label; list figures 600 (comfortable) / 500 (compact).
- **Pure logic out of markup**: formatting, grouping and classification live in `Updog.Core` helpers with tests (`TransactionDisplay`, `MoneyDisplay`, `TextDisplay`, `AccountGrouping`); components stay presentational.
- **Preview before wiring**: prototype variants on a throwaway route with synthetic data, check dark + light and desktop + mobile, then wire into the real components and delete the prototype. To see real pages without an Up token, point `UpBankApiClient` at a local mock server serving synthetic JSON (temporarily; never commit it). Check mobile in a narrow `<iframe>`, not by resizing the viewport.

## Building blocks

| Component | Use it for |
| --- | --- |
| `PageHeader` | Every page's title; optional muted subtitle (only when the title says too little) and page-level `Actions` (e.g. a timeframe select). |
| `Panel` | A titled region. `Boxed` (default) is the bordered card with a tinted head, like a comfortable day card; `Flush` lets rows run edge to edge inside it; `Boxed="false"` is a plain titled region for content that draws its own borders (the transaction list). `Aside` holds a muted summary or control. Replaces `MudPaper` + `h6`. |
| `StatStrip` + `Stat` | The figures at the top of an insight: label, one figure, qualifier directly under it. `Credit` only for money in; out and remaining are neutral and unsigned; net uses `MoneyDisplay.NetText`. `Lead` makes one stat the headline (spans a row on mobile). |
| `.page-bar` | Filters and pagers as a flat row of inputs with no surrounding paper; selects share a line and cap at 14rem. |
| `.acct-item` | An account as a link row, identical for every kind so rows are equally tall: a fixed 2.5rem icon cell (the saver's emoji, else a Material icon for the kind), the name (with small flag icons for Locked, Round-ups, Auto-transfer, each with a tooltip and visually-hidden label), one muted line (`2Up`, product, goal date, ...) and the balance with `of <goal>` under it. A saver with a goal adds one full-width bar (`.acct-bar`, `role="progressbar"`, saver colour, success when reached), the only thing that makes a row taller. Rail colour is the account kind (spending = primary, essentials/savers/maybuys = info, other = muted); group totals sit in the panel `Aside` only when a group has more than one account. |
| `.ledger` | Plain aligned `<table>` for non-transaction rows (muted uppercase headers, right-aligned numbers, hairline rows). |
| `.action-row` | A button beside the sentence that says what it does; the primary action is the safe, common one (Quick update), the heavy one is outlined. |
| `.updog-muted` | Empty and status lines. |
| `LoadingSkeleton` | Loading state for a page: `Stats`, `Charts` and `Rows` give placeholders shaped like the content that replaces them, so nothing jumps. Not for spinners over long, status-reporting work (Data Management, Get started keep a spinner plus a muted status line). When a list is replaced rather than first shown, keep the old one and dim it with `.is-loading` + `aria-busy`. |
| `ChartStyle.TimeSeries()` | Options for every time-series chart: accent line (not MudBlazor's default blue), whole-dollar axis, fewer ticks, no legend. Stacked/Sankey charts use the bucket palette. |

Rule of thumb: don't draw a box around something that already draws boxes (day cards in a bordered panel read as double chrome), and don't colour a figure unless the colour is information.

## Navigation

The drawer only lists what the user can use: logged out it is just About and Login; Home Loan appears only when the user has a loan. Disabled links are noise (absent data renders nothing). Groups: everyday pages, then Data Management and Debug, then About and Logout, separated by dividers. A skip link and an `aria-label` on the menu button are part of the shell.

## Where to apply next

- **Debug tables** (`ExpandableResourceTable`, `DebugFilterPanel`): raw viewers still use `MudTable`; move to the `.ledger` pattern with expandable detail.
- **Chart colours**: the Salary Sankey and Spending bars use fixed bucket hex colours, including a near-white "uncategorized" that nearly vanishes on the light theme; pick a theme-safe neutral. MudBlazor's tick spacing (powers of two) can't be set directly.
- **Account detail**: an account page (balance, recent transactions via `TransactionList`) would give the Accounts rows a better destination than the filtered Transactions page.
