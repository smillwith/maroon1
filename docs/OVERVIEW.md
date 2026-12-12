# maroon1 — Overview

**maroon1** is a monorepo for a central integration service between **Twilio SMS**, **Azure SQL** (logging and account management), **Microsoft Foundry** (AI content generation, planned), and **Hangfire** (scheduled jobs when communication gaps occur, planned). The HTTP edge is a .NET Minimal API (`api/`) with a companion unit test project (`api.tests/`).

## Product model

- A **subscriber** is an end-user who must hold an **Active** **subscription** to use the service (enforcement on inbound SMS is a follow-up; schema exists today).
- The subscription’s primary key for messaging is **mobile number** (E.164), used as the target for AI-generated responses—either triggered by inbound user messages or by timed jobs when there has been no recent communication.

## Goals

- Provide a single, well-governed HTTP surface for Twilio-related workflows (SMS first; voice and status callbacks later).
- Validate and process webhooks reliably with clear extension points for business logic and persistence.
- Deploy consistently across environments using containers, GitHub Actions, and Azure.

## In progress (foundation)

- Inbound Twilio SMS webhook with signature validation.
- Azure SQL logging via Dapper and entity `*Store` classes (see [`DATA.md`](DATA.md)).
- Subscription data model for future account management and gating.

## Non-goals (still)

- Outbound SMS orchestration, Foundry integration, and Hangfire jobs in this round.
- Full Azure infrastructure-as-code (added when environments are defined).
- Dynamic / agentic configuration bootstrap (follow-up in `ARCHITECTURE.md`).
- Multi-tenant auth and admin APIs.

## Repository layout

| Path | Purpose |
|------|---------|
| `api/` | ASP.NET Core Minimal API (`Maroon1.Api`) |
| `api.tests/` | xUnit tests (`Maroon1.Api.Tests`) |
| `db/migrations/` | Versioned SQL schema scripts |
| `docs/` | Architecture and operational documentation |
| `.github/workflows/` | CI (and future CD) pipelines |
| `Dockerfile` | Container image for Azure App Service |

## Planned platform

| Area | Direction |
|------|-----------|
| Config & secrets | **Azure App Configuration** (+ **Key Vault** references) |
| Images | **Azure Container Registry (ACR)** ← GitHub Actions |
| Hosting | **Azure App Service** (Linux containers from ACR) |
| Data | **Azure SQL** — Dapper, scripts in `db/migrations/` |
| Objects / files | **Azure Blob Storage** (TBD use cases) |
| Agents | **Microsoft Foundry** (Azure AI; integration TBD) |
| Jobs | **Hangfire** — periodic AI content to subscribers (TBD) |
| CI/CD | **GitHub Actions** → build, test, push to ACR, deploy |
| Integration | **Twilio** webhooks and REST APIs |

## Local development

Requires [.NET SDK 10](https://dotnet.microsoft.com/download) or newer (see `global.json` when present).

```bash
dotnet restore maroon1.slnx
dotnet build maroon1.slnx
dotnet test maroon1.slnx
dotnet run --project api/Maroon1.Api.csproj
```

### HTTP endpoints

| Method | Path | Purpose |
|--------|------|---------|
| `GET` | `/` | Service identity payload |
| `GET` | `/health` | Liveness (no database) |
| `GET` | `/ready` | Readiness (SQL ping when `ConnectionStrings:Maroon1` is set) |
| `POST` | `/webhooks/twilio/sms/incoming` | Twilio inbound SMS webhook |

OpenAPI document in Development (`MapOpenApi`).

See [`TWILIO.md`](TWILIO.md) for webhook setup and [`DATA.md`](DATA.md) for database setup.

## Configuration

1. Copy or edit [`api/appsettings.develop.json`](../api/appsettings.develop.json) and set your App Configuration store URL:

   ```json
   {
     "AzureAppConfiguration": {
       "Endpoint": "https://<your-store>.azconfig.io"
     }
   }
   ```

2. Sign in with credentials that can read that store (e.g. `az login` for local dev).

3. Run the API. When `Endpoint` is set, startup loads settings from Azure App Configuration (including Key Vault–backed values). When empty, only local `appsettings` and environment variables apply.

### Application keys

| Key | Purpose |
|-----|---------|
| `ConnectionStrings:Maroon1` | Azure SQL connection string |
| `Twilio:AuthToken` | Webhook signature validation (skip when empty—dev only) |
| `Twilio:WebhookBaseUrl` | Public URL base for validation behind proxies |
| `Twilio:AccountSid` | Optional metadata |

Do not commit secrets to this repository—the develop file should contain only the **App Configuration endpoint URL**, not Twilio tokens or SQL passwords.