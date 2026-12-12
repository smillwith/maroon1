# Agent guide — maroon1

Monorepo for **maroon1**, a Twilio wrapper and webhook processing service (foundation phase).

## Layout

- `api/` — .NET 10 Minimal API (`Maroon1.Api`), entrypoint `Program.cs`
  - `Configuration/` — App Configuration bootstrap, DI (`AddMaroon1DataServices`)
  - `Data/` — `SqlConnectionFactory`, `DataStore` base
  - `Models/` — entity POCOs
  - `Stores/` — Dapper data access per table (`IncomingSmsLogStore`, `SubscriptionStore`)
  - `Twilio/` — signature validation and webhook endpoint mapping
  - `Webhooks/` — HTTP handlers (e.g. inbound SMS)
- `api.tests/` — xUnit (`Maroon1.Api.Tests`)
- `db/migrations/` — versioned SQL schema scripts
- `db/seed/` — optional manual seed data
- `maroon1.slnx` — solution file
- `docs/OVERVIEW.md`, `docs/ARCHITECTURE.md`, `docs/DATA.md`, `docs/TWILIO.md` — product and system context

## Commands

```bash
dotnet restore maroon1.slnx
dotnet build maroon1.slnx
dotnet test maroon1.slnx
dotnet run --project api/Maroon1.Api.csproj
docker build -t maroon1-api .
```

## Conventions

- Prefer minimal scope: extend `api/` incrementally; keep `Program.cs` thin.
- **SQL:** Dapper + `*Store` classes inheriting `DataStore`; connection string `ConnectionStrings:Maroon1`.
- **Twilio:** validate signatures when `Twilio:AuthToken` is set; inbound route `POST /webhooks/twilio/sms/incoming`.
- Target **ACR** + **App Service**, **App Configuration** for all secrets/settings (`api/appsettings.develop.json` for local endpoint), **Azure SQL** / **Blob** / **Microsoft Foundry** per `docs/ARCHITECTURE.md`. Agentic dynamic startup: not yet implemented.
- No secrets in source; use configuration providers and documented env vars.
- CI lives in `.github/workflows/ci.yml`; extend for CD when Azure environments exist.
- Tests: mock stores for webhook handler; unit-test Twilio validator; `WebApplicationFactory` for host smoke tests.

## Cursor rules

See `.cursor/rules/` for file-specific and always-on project guidance.