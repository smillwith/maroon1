# maroon1

Central **Twilio** wrapper and **webhook processing** service. Integrates inbound SMS with **Azure SQL** for logging and subscription data; **Microsoft Foundry** and **Hangfire** are planned for AI-generated outbound content.

## What's in the repo

| Component | Location |
|-----------|----------|
| API | [`api/`](api/) — ASP.NET Core Minimal API (`net10.0`) |
| Tests | [`api.tests/`](api.tests/) — xUnit |
| Database scripts | [`db/migrations/`](db/migrations/) |
| Docs | [`docs/OVERVIEW.md`](docs/OVERVIEW.md), [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md), [`docs/DATA.md`](docs/DATA.md), [`docs/TWILIO.md`](docs/TWILIO.md) |
| Container | [`Dockerfile`](Dockerfile) — Linux image for Azure App Service |
| CI | [`.github/workflows/ci.yml`](.github/workflows/ci.yml) |

## Planned stack

- **Runtime:** .NET 10 in **Docker** on **Azure App Service** (Linux containers from **ACR**)
- **Configuration:** **Azure App Configuration** (+ Key Vault) for all keys, connection strings, and third-party secrets
- **Data:** **Azure SQL** with **Dapper**; migrations in `db/migrations/`
- **Agents:** **Microsoft Foundry** (integration TBD)
- **Jobs:** **Hangfire** (integration TBD)
- **Delivery:** **GitHub** + **GitHub Actions** → ACR → App Service

Local App Configuration endpoint: set `AzureAppConfiguration:Endpoint` in [`api/appsettings.develop.json`](api/appsettings.develop.json) (see [`docs/OVERVIEW.md`](docs/OVERVIEW.md#configuration)).

Apply [`db/migrations/001_subscriptions_and_incoming_sms.sql`](db/migrations/001_subscriptions_and_incoming_sms.sql) before using the Twilio webhook with SQL logging (see [`docs/DATA.md`](docs/DATA.md)).

## Prerequisites

- [.NET SDK 10](https://dotnet.microsoft.com/download) or compatible version
- Docker (optional, for container builds or local SQL Server)

## Quick start

```bash
dotnet restore maroon1.slnx
dotnet build maroon1.slnx
dotnet test maroon1.slnx
dotnet run --project api/Maroon1.Api.csproj
```

Then open `https://localhost:5xxx/` (see console output) or call:

- `GET /` — service metadata
- `GET /health` — liveness
- `GET /ready` — SQL readiness when `ConnectionStrings:Maroon1` is configured
- `POST /webhooks/twilio/sms/incoming` — Twilio inbound SMS (see [`docs/TWILIO.md`](docs/TWILIO.md))

In Development, OpenAPI is mapped via `MapOpenApi()`.

## Docker

```bash
docker build -t maroon1-api .
docker run --rm -p 8080:8080 maroon1-api
```

The container listens on **8080** (`ASPNETCORE_URLS=http://+:8080`).

## Contributing

1. Create a branch from `main`.
2. Keep changes focused; run `dotnet test` locally.
3. Open a pull request; CI must pass.

Agent and editor guidance: [`AGENTS.md`](AGENTS.md) and [`.cursor/rules/`](.cursor/rules/).

## License

TBD.