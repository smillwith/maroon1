# Agent guide — maroon1

Monorepo for **maroon1**, a Twilio wrapper and webhook processing service (foundation phase).

## Layout

- `api/` — .NET 10 Minimal API (`Maroon1.Api`), entrypoint `Program.cs`
- `functions/` — Azure Functions isolated worker (`Maroon1.Functions`), Twilio webhook at `POST /api/webhook`
- `api.tests/` — xUnit (`Maroon1.Api.Tests`)
- `maroon1.slnx` — solution file
- `docs/OVERVIEW.md`, `docs/ARCHITECTURE.md` — product and system context

## Commands

```bash
dotnet restore maroon1.slnx
dotnet build maroon1.slnx
dotnet test maroon1.slnx
dotnet run --project api/Maroon1.Api.csproj
func start --csharp-isolated --project functions/Maroon1.Functions/Maroon1.Functions.csproj
docker build -t maroon1-api .
```

## Conventions

- Prefer minimal scope: extend `api/` incrementally; extract services when logic grows beyond trivial endpoints.
- **Twilio webhooks** hit the staging **Azure Function** (`func-maroon1-stg`); **App Service** + **ACR** remain the documented path for the containerized Minimal API.
- Target **App Configuration** for secrets/settings (`api/appsettings.develop.json` for local endpoint), **Azure SQL** / **Blob** / **Microsoft Foundry** per `docs/ARCHITECTURE.md`. Agentic dynamic startup: not yet implemented.
- No secrets in source; use configuration providers and documented env vars.
- CI: `.github/workflows/ci.yml`. Staging function CD: `.github/workflows/deploy-function-staging.yml` on `develop` (OIDC repo variables).

## Cursor rules

See `.cursor/rules/` for file-specific and always-on project guidance.