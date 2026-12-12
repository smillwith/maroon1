# Architecture (foundation)

This document describes the shape of **maroon1** as the solution grows. The API now includes Twilio inbound SMS webhooks and a Dapper-based SQL data layer; Hangfire, Foundry, and outbound SMS remain planned.

## Azure platform map

| Service | Role in maroon1 |
|---------|-----------------|
| **Azure App Configuration** | Central store for app settings, feature flags, Key Vault references; loaded at API startup when an endpoint is configured. |
| **Azure Key Vault** (via App Configuration) | Twilio auth tokens, SQL connection strings, and other secrets—not stored in source control. |
| **Azure Container Registry (ACR)** | Private registry for API container images built in GitHub Actions and pulled by App Service. |
| **Azure App Service** | Hosts the Linux container (from ACR) that runs the Minimal API. |
| **Azure SQL** | Subscriptions, inbound SMS audit logs; Dapper + versioned scripts in `db/migrations/`. |
| **Azure Blob Storage** | Object storage for payloads and artifacts (e.g. webhook bodies, media, exports)—exact buckets and lifecycle TBD. |
| **Microsoft Foundry** (Azure AI / agent platform) | Target platform for agentic workflows and AI-generated subscriber content; integration TBD. |
| **Hangfire** (planned) | Background jobs to trigger AI content when communication gaps exceed configured thresholds. |

## Domain model (foundation)

| Concept | Storage | Notes |
|---------|---------|--------|
| **Subscription** | `dbo.Subscriptions` | Subscriber entitlement; `MobileNumber` (E.164); `Status` (Active / Inactive / Cancelled). |
| **Incoming SMS log** | `dbo.IncomingSmsLogs` | One row per validated inbound webhook; raw form JSON retained. |

Future: link logs to `SubscriptionId`, idempotency on `MessageSid`, outbound delivery logs.

## High-level flow

```mermaid
flowchart TB
  subgraph ingress [Ingress]
    Twilio[Twilio SMS]
  end

  subgraph azure [Azure]
    AppService[App Service - Linux container]
    API[maroon1 API]
    AppConfig[App Configuration]
    KV[Key Vault]
    ACR[Container Registry]
    SQL[(Azure SQL)]
    Blob[Blob Storage - TBD]
    Foundry[Microsoft Foundry - TBD]
    HF[Hangfire - TBD]
  end

  subgraph delivery [Delivery]
    GH[GitHub Actions]
  end

  Twilio -->|POST webhook| AppService
  AppService --> API
  API --> AppConfig
  AppConfig --> KV
  API -->|Dapper stores| SQL
  API -.-> Blob
  API -.-> Foundry
  HF -.->|scheduled sends| API
  HF -.-> Foundry
  GH -->|build push image| ACR
  ACR -->|pull| AppService
  GH -->|deploy| AppService
```

### Inbound SMS (implemented)

1. Twilio POSTs form data to `/webhooks/twilio/sms/incoming`.
2. API validates `X-Twilio-Signature` when `Twilio:AuthToken` is configured.
3. [`IncomingSmsWebhookHandler`](../api/Webhooks/IncomingSmsWebhookHandler.cs) maps the form to [`IncomingSmsLog`](../api/Models/IncomingSmsLog.cs) and [`IncomingSmsLogStore`](../api/Stores/IncomingSmsLogStore.cs) persists to SQL.
4. API returns empty TwiML (no reply).

Subscription lookup exists via [`SubscriptionStore`](../api/Stores/SubscriptionStore.cs) but is **not** used to gate webhooks yet.

## API layer (`api/`)

- **Style:** ASP.NET Core Minimal APIs — thin [`Program.cs`](../api/Program.cs); webhooks mapped via [`TwilioWebhookExtensions`](../api/Twilio/TwilioWebhookExtensions.cs).
- **Startup configuration:** `AddMaroon1Configuration()` + `AddMaroon1DataServices()` (see [`Maroon1DataServiceExtensions`](../api/Configuration/Maroon1DataServiceExtensions.cs)).
- **Implemented:**
  - Twilio webhook signature validation
  - Inbound SMS logging to SQL
  - Structured logging (`MessageSid`, `From`, `To`)
- **Planned:**
  - Idempotent processing of callback payloads
  - Outbound Twilio REST calls
  - Subscription enforcement on ingress

## Data access

- **ORM:** [Dapper](https://github.com/DapperLib/Dapper) with parameterized SQL in store classes.
- **Pattern:** Each entity has a `*Store` class inheriting [`DataStore`](../api/Data/DataStore.cs). Connection management is centralized in [`SqlConnectionFactory`](../api/Data/SqlConnectionFactory.cs).
- **Migrations:** Manual application of scripts under `db/migrations/` (no EF migrations).
- Details: [`docs/DATA.md`](DATA.md).

## Data & object storage

- **Azure SQL:** transactional state (subscriptions, logs); connection `ConnectionStrings:Maroon1`.
- **Azure Blob Storage:** non-relational binaries and large JSON archives; access via managed identity from the API (not wired in code yet).

## Configuration & secrets

- **Canonical store:** Azure App Configuration holds keys, connection strings, and third-party secrets (often as Key Vault references).
- **Local:** Set the App Configuration store URL in [`api/appsettings.develop.json`](../api/appsettings.develop.json). The file is optional at runtime; when `Endpoint` is empty, the API runs on local `appsettings` and environment variables only.
- **Authentication to App Configuration:** `DefaultAzureCredential` (local: Azure CLI, Visual Studio, or other dev credentials; Azure: managed identity on App Service).
- **Deployed environments:** Prefer environment variables or App Service settings for `AzureAppConfiguration__Endpoint`; avoid baking environment-specific URLs into the container image.
- **Never** commit real secrets to git. The App Configuration endpoint URL is not secret; credentials are obtained via Azure identity.

Twilio webhook setup: [`docs/TWILIO.md`](TWILIO.md).

### Startup today vs. dynamic environments

The current bootstrap is **static**: one configured App Configuration endpoint per process at startup. **Agentic startup in dynamic environments** (e.g. discovering the right store, labels, or Foundry project at run time) is not implemented yet—that is an explicit follow-up.

## Container build & deployment

1. **GitHub** hosts source; **GitHub Actions** runs CI on `main` and pull requests.
2. **Docker** image built from root `Dockerfile`; image pushed to **ACR** (workflow to be added).
3. **Azure App Service** pulls from ACR and runs the Linux container on port **8080**.

Environment-specific workflow jobs (dev/staging/prod), Azure OIDC, and ACR login will be added when subscription and naming are finalized. Staging deploy notes may live in `docs/DEPLOYMENT-STAGING.md` when added.

## Microsoft Foundry (planned)

Foundry is the intended home for **agentic** capabilities that go beyond synchronous webhook handling (e.g. multi-step reasoning, tool use against Twilio or internal APIs). Boundaries between the Minimal API (webhook edge) and Foundry-hosted agents are TBD; likely the API remains the trusted Twilio entrypoint while agents run behind private networking and shared App Configuration keys.

## Hangfire (planned)

Periodic jobs will identify subscribers with Active subscriptions and no recent inbound/outbound activity, invoke Foundry for AI-generated content, and send SMS via Twilio. Job storage and hosting (SQL vs. dedicated worker) are TBD.

## Testing (`api.tests/`)

- **Unit tests** for Twilio signature validation and webhook handler (mocked store).
- **Smoke tests** via `WebApplicationFactory<Program>` for host startup and `/health`.
- **Integration tests** (future): SQL test containers for store classes.

## Security

- Validate Twilio request signatures on every webhook route when `Twilio:AuthToken` is configured.
- Use least-privilege managed identities for App Configuration, Key Vault, SQL, Blob, and ACR pull.
- Prefer signature validation over IP allow lists for Twilio traffic.