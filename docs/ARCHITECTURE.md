# Architecture (foundation)

This document describes the intended shape of **maroon1** as the solution grows. The current codebase is intentionally minimal.

## High-level flow (target state)

```mermaid
flowchart LR
  Twilio[Twilio] -->|HTTPS webhooks| AppService[Azure App Service]
  AppService --> API[maroon1 API container]
  API --> AppConfig[Azure App Configuration]
  API --> SQL[(Azure SQL - TBD)]
  GH[GitHub Actions] -->|build, test, deploy| AppService
```

## API layer (`api/`)

- **Style:** ASP.NET Core Minimal APIs — endpoints defined in `Program.cs` and future extension classes.
- **Responsibilities (future):**
  - Twilio webhook signature validation
  - Idempotent processing of callback payloads
  - Orchestration of outbound Twilio REST calls
  - Correlation IDs and structured logging for operations

## Data layer (TBD)

Likely **Azure SQL** for durable state (conversation state, delivery logs, idempotency keys). Choices still open:

- ORM vs. micro-ORM vs. raw SQL
- Migration strategy (EF Core migrations, DbUp, etc.)
- Connection string sourcing via App Configuration

## Configuration & secrets

- **Local:** `appsettings.Development.json`, user secrets (optional), environment variables.
- **Azure:** [Azure App Configuration](https://learn.microsoft.com/azure/azure-app-configuration/overview) as the central store; reference Key Vault for sensitive values.
- **Never** commit tokens, connection strings, or Twilio auth tokens to git.

## Deployment

1. **GitHub** hosts source; **GitHub Actions** runs CI on `main` and pull requests.
2. **Docker** image built from root `Dockerfile` (multi-stage, `aspnet` runtime on port 8080).
3. **Azure App Service** runs the Linux container; Windows App Service plans can still run Linux containers — platform choice is an ops decision per environment.

Environment-specific workflow jobs (dev/staging/prod) and Azure login/OIDC will be added when subscription and naming are finalized.

## Testing (`api.tests/`)

- **Unit tests** against libraries and pure logic as they are extracted from `Program.cs`.
- **Integration tests** (future): `WebApplicationFactory<Program>` for HTTP endpoints; test containers or emulators for SQL when the data layer exists.

## Security notes (future work)

- Validate Twilio request signatures on every webhook route.
- Use least-privilege managed identities for App Configuration and SQL.
- Rate limiting and IP allow lists only if product requirements demand them (Twilio delivers from known ranges; prefer signature validation).