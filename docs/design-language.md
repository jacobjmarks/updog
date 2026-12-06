# Design language

Distilled from the transaction list (`TransactionList` / `TransactionItem` / `TransactionAvatar`, styles in `.txn-*` in `Updog.WebApp/wwwroot/css/app.css`). Use it when building or uplifting any other surface. MudBlazor still supplies the shell (layout, inputs, dialogs, charts); this governs how *data* is presented.

## Principles

1. **Content sets the hierarchy, not chrome.** Each item has one primary (what it is), one figure (how much), muted secondary text, and everything rare goes behind a click. No icons, borders or badges that repeat what the text already says.
2. **Colour is information.** Exactly one decorative channel: the spending-bucket colour (rail, avatar tint, category text), which matches the Spending charts. Semantic colours are reserved: success = money in, warning = pending. Never use colour for ornament.
3. **Progressive disclosure.** Rows show what you need to recognise and compare; click for the rest (`aria-expanded`, a native `<button>`, no hover-only affordances). Absent data renders nothing, except where absence is meaningful ("Uncategorized", muted).
4. **Numbers are first-class.** Tabular figures, right-aligned, one amount column. Outgoing is unsigned (spending is the common case); only money in is `+` and green. Qualifiers (pending, foreign, round-up) sit directly under the amount they qualify.
5. **Density is the user's choice.** Same data in two layouts (Comfortable / Compact), toggled and persisted, never two different feature sets. Compact is an aligned ledger; comfortable is roomy cards.
6. **Responsive by folding, not hiding.** Columns that don't fit (time, category, account) move under the name rather than disappearing. Breakpoints: 1100px (drop account column), 600px (single column).
7. **Group, then summarise.** Group by a meaningful key (day) with a header carrying a summary (net total).
8. **Theme-aware by construction.** Derive colours from MudBlazor palette variables with `color-mix` (e.g. category text is the bucket colour mixed 55% into `--mud-palette-text-primary`), so dark/light both work and text keeps contrast. Hard-coded colours are only the bucket colours.
9. **Accessible by default.** Semantic elements (`article`, `button`, `dl`, `section`/`header`), visible `:focus-visible`, decorative bits `aria-hidden`.

## Mechanics to reuse

- **Scoped tokens**: component CSS defines its variables on the root (`--txn-muted`, `--txn-line`, `--txn-hover`, `--txn-rail`, `--txn-tint`) and everything else reads them. When a second feature needs them, promote to shared `--updog-*` names instead of copying.
- **Prefix classes** by component family (`.txn-*`); never add generic global classes.
- **Spacing**: rem-based, small steps (`.15 .35 .75 1.1rem`); 1px palette-derived lines; `.75rem` radius for cards; 3px (compact) / 4px (comfortable) rail.
- **Type**: name 1rem/500, secondary .8rem muted, tertiary/flags .75rem, figures 600 (comfortable) / 500 (compact).
- **Pure logic out of markup**: formatting and classification live in `Updog.Core` helpers with tests (`TransactionDisplay`); components stay presentational.
- **Preview before wiring**: prototype variants on a throwaway route with synthetic data, check dark + light and desktop + mobile, then wire into the real components and delete the prototype.

## Where to apply next

- **Accounts / Home loan**: account cards as rail items (rail = account type), balance as the right-aligned figure, ownership/type as muted secondary.
- **Salary / Insights summaries**: period rows as grouped list with summary headers; one figure per row; qualifiers under the figure.
- **Debug and Data Management tables**: the compact ledger pattern (aligned columns, muted headers, expandable detail) instead of raw `MudTable`s.
- **Empty and loading states**: one muted line, same typography as secondary text.
