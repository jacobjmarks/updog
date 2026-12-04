# updog

A personal-finance viewer for [Up Bank](https://up.com.au), built on the [Up API](https://developer.up.com.au). Blazor WebAssembly + MudBlazor on .NET 10.

**Use it now: https://jacobjmarks.dev/updog** (no install needed; just enter an Up personal access token).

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

See [AGENTS.md](AGENTS.md).
