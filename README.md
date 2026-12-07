# updog

A personal-finance viewer for [Up Bank](https://up.com.au), built on the [Up API](https://developer.up.com.au). Blazor WebAssembly + MudBlazor on .NET 10.

https://jacobjmarks.dev/updog (you'll need an Up personal access token)

![Accounts page](docs/images/accounts-dark-desktop.png)

<sub>Every screenshot here uses invented demo data, not a real account.</sub>

## What it does

### See every account at a glance

Spending accounts, Essentials, savers, Maybuys and your home loan are grouped by product, with a combined balance for each group. Savers show goal progress and goal dates, plus small flags for locked, round-up and auto-transfer settings. It works on a phone too.

<img src="docs/images/accounts-dark-mobile.png" alt="Accounts page on a phone" width="260">

### Browse your transactions

A day-by-day list (or a compact one) across all accounts or a single account, with categories, pending items, round-ups and the 2Up partner who made each purchase. Click a row for the full detail.

![Transactions page](docs/images/transactions-dark-desktop.png)

### Understand where the money goes

**Spending** breaks spend into category groups by month, for one account or all your spending accounts, and filters by timeframe, category or tag.

![Spending insights](docs/images/spending-dark-desktop.png)

**Total balance** shows money in, money out and your balance over time across everything except the home loan.

![Total balance insights](docs/images/total-balance-dark-desktop.png)

**Salary** follows each pay period, tracing your salary through what you spent (by category) to what was left over.

![Salary insights](docs/images/salary-dark-desktop.png)

### Keep an eye on the home loan

Balance, total drawdown, repayments and interest charged, with the balance and interest over time.

![Home loan](docs/images/home-loan-dark-desktop.png)

## Privacy

updog is a static web app: no server, no backend. Your API key and data are fetched and cached only in your browser (localStorage if "remember me" is ticked, otherwise sessionStorage), and requests go directly from your browser to Up.

## Run locally

Requires the .NET 10 SDK.

```
dotnet run --project Updog.WebApp
```

Then open http://localhost:5186 and enter an Up personal access token.

## Build and test

```
dotnet build
dotnet test
dotnet publish Updog.WebApp -o out
```

Pushes to `main` are built, tested and deployed to GitHub Pages by `.github/workflows/build-test-deploy.yml`.

## Contributing / AI agents

See [AGENTS.md](AGENTS.md). The demo screenshots come from [scripts/demo](scripts/demo/capture.mjs), which serves fake Up API data to the unmodified app.
