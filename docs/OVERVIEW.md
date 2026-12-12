# maroon1 — Overview

**maroon1** is a monorepo for a central integration service that wraps Twilio capabilities and processes inbound webhooks. The first deliverable in this repository is a .NET Minimal API (`api/`) with a companion unit test project (`api.tests/`).

## Goals

- Provide a single, well-governed HTTP surface for Twilio-related workflows (voice, SMS, status callbacks, and future channels).
- Validate and process webhooks reliably with clear extension points for business logic.
- Deploy consistently across environments using containers, GitHub Actions, and Azure.

## Non-goals (initial foundation)

- Production Twilio handlers, persistence, or multi-tenant auth.
- Full Azure infrastructure-as-code (will be added when environments are defined).
- Dynamic / agentic configuration bootstrap (documented as a follow-up in `ARCHITECTURE.md`).

## Repository layout

| Path | Purpose |
|------|---------|
| `api/` | ASP.NET Core Minimal API (`Maroon1.Api`) |
| `api.tests/` | xUnit tests (`Maroon1.Api.Tests`) |
| `docs/` | Architecture and operational documentation |
| `.github/workflows/` | CI (and future CD) pipelines |
| `Dockerfile` | Container image for Azure App Service |

## Planned platform

| Area | Direction |
|------|-----------|
| Config & secrets | **Azure App Configuration** (+ **Key Vault** references) — all keys, connection strings, and third-party secrets |
| Images | **Azure Container Registry (ACR)** ← GitHub Actions |
| Hosting | **Azure App Service** (Linux containers from ACR) |
| Data | **Azure SQL** (TBD) |
| Objects / files | **Azure Blob Storage** (TBD use cases) |
| Agents | **Microsoft Foundry** (Azure AI agent platform; integration TBD) |
| CI/CD | **GitHub Actions** → build, test, push to ACR, deploy per environment |
| Integration | **Twilio** webhooks and REST APIs |

## Local development

Requires [.NET SDK 10](https://dotnet.microsoft.com/download) or newer (see `global.json` when present).

```bash
dotnet restore maroon1.slnx
dotnet build maroon1.slnx
dotnet test maroon1.slnx
dotnet run --project api/Maroon1.Api.csproj
```

Default endpoints:

- `GET /` — service identity payload
- `GET /health` — liveness-style health check
- OpenAPI document in Development (`MapOpenApi`)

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

Do not commit secrets to this repository—the develop file should contain only the **endpoint URL**, not Twilio tokens or connection strings.