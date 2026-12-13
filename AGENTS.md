# Agent guide — maroon1

Monorepo for **maroon1**, **Subscriber** SMS chat via Twilio and a Foundry-backed **Agent** (implementation in progress per roadmap).

## Layout

- `api/` — .NET 10 Minimal API (`Maroon1.Api`), entrypoint `Program.cs`
- `functions/` — Azure Functions isolated worker (`Maroon1.Functions`), Twilio webhook at `POST /api/webhook` (SQL request logging when `ConnectionStrings:Maroon1` is set)
- `lib/Maroon1.Configuration` — shared App Configuration bootstrap
- `lib/Maroon1.Persistence` — Dapper SQL access (`WebhookRequestLogs`, future chat repositories)
- `lib/Maroon1.Agent` — Foundry conversation client (`POST /api/agent/test`)
- `db/scripts/` — versioned SQL DDL (apply manually until a migration runner exists)
- `api.tests/` — xUnit (`Maroon1.Api.Tests`)
- `maroon1.slnx` — solution file
- `docs/CHAT.md` — product domain (start here for chat work)
- `docs/ROADMAP.md` — phases 1–3 implementation order
- `docs/OVERVIEW.md`, `docs/ARCHITECTURE.md` — platform context
- `docs/DATA-MODEL.md`, `docs/TWILIO-SMS.md`, `docs/AGENT-FOUNDRY.md` — technical designs
- `docs/DECISIONS.md` — ADRs
- `.cursor/plans/chat_mvp_twilio_first.plan.md` — implementation todos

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
- **Twilio-first** slice before any SPA test UI ([DECISIONS.md](docs/DECISIONS.md)).
- **Subscriber** in code and SQL; **User** only as prose alias ([CHAT.md](docs/CHAT.md)).
- **Dapper** for SQL; versioned scripts in `db/scripts/`—**no Entity Framework** ([DATA-MODEL.md](docs/DATA-MODEL.md)).
- Target **ACR** + **App Service**, **App Configuration** for secrets (`api/appsettings.develop.json` for local endpoint), **Azure SQL** / **Blob** / **Foundry** per `docs/ARCHITECTURE.md`. Agentic dynamic startup: not yet implemented.
- No secrets in source; use configuration providers and documented env vars.
- CI: `.github/workflows/ci.yml`. Staging function CD: `.github/workflows/deploy-function-staging.yml` on `develop` (OIDC repo variables).

## Cursor rules

See `.cursor/rules/` for file-specific and always-on project guidance.