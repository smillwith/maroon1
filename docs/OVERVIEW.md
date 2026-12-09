# maroon1 — Overview

**maroon1** is a monorepo for a central integration service that wraps Twilio capabilities and processes inbound webhooks. The first deliverable in this repository is a .NET Minimal API (`api/`) with a companion unit test project (`api.tests/`).

## Goals

- Provide a single, well-governed HTTP surface for Twilio-related workflows (voice, SMS, status callbacks, and future channels).
- Validate and process webhooks reliably with clear extension points for business logic.
- Deploy consistently across environments using containers, GitHub Actions, and Azure.

## Non-goals (initial foundation)

- Production Twilio handlers, persistence, or multi-tenant auth.
- Full Azure infrastructure-as-code (will be added when environments are defined).

## Repository layout

| Path | Purpose |
|------|---------|
| `api/` | ASP.NET Core Minimal API (`Maroon1.Api`) |
| `api.tests/` | xUnit tests (`Maroon1.Api.Tests`) |
| `docs/` | Architecture and operational documentation |
| `.github/workflows/` | CI (and future CD) pipelines |
| `Dockerfile` | Container image for Azure App Service |

## Planned platform (TBD details)

| Area | Direction |
|------|-----------|
| Data | Likely **Azure SQL**; schema and ORM choice TBD |
| Secrets & config | **Azure App Configuration** (and Key Vault references as needed) |
| Hosting | **Azure App Service** running **Linux containers** built from this repo |
| CI/CD | **GitHub Actions** → build, test, publish image, deploy per environment |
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

Runtime settings today live in `api/appsettings.json` and environment variables. Production secrets and feature flags are intended to flow from **Azure App Configuration** once wired; do not commit secrets to this repository.