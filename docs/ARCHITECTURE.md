# Architecture (foundation)

This document describes the intended shape of **maroon1** as the solution grows. The current codebase is intentionally minimal.

## Azure platform map

| Service | Role in maroon1 |
|---------|-----------------|
| **Azure App Configuration** | Central store for app settings, feature flags, Key Vault references; loaded at API startup when an endpoint is configured. |
| **Azure Key Vault** (via App Configuration) | Twilio auth tokens, SQL connection strings, and other secrets—not stored in source control. |
| **Azure Container Registry (ACR)** | Private registry for API container images built in GitHub Actions and pulled by App Service. |
| **Azure Functions** (Flex Consumption) | Public **HTTPS webhook** entry for Twilio (`POST /api/webhook`); isolated .NET worker in staging. |
| **Azure App Service** | Hosts the Linux container (from ACR) that runs the Minimal API. |
| **Azure SQL** | **Subscriber** chat state: conversations, messages, Twilio idempotency—see [DATA-MODEL.md](DATA-MODEL.md). Access via **Dapper** (no EF). |
| **Azure Blob Storage** | Object storage for payloads and artifacts (e.g. webhook bodies, media, exports)—exact buckets and lifecycle TBD. |
| **Microsoft Foundry** (Azure AI / agent platform) | Chat completions for the in-app **Agent**; deployed Foundry agents later—see [AGENT-FOUNDRY.md](AGENT-FOUNDRY.md). |

## SMS chat flow (primary product)

Subscriber two-way SMS: Twilio webhook → SQL → Foundry chat → SMS reply. Sequence and glossary: [CHAT.md](CHAT.md). Twilio details: [TWILIO-SMS.md](TWILIO-SMS.md).

## High-level flow (target state)

```mermaid
flowchart TB
  subgraph ingress [Ingress]
    Twilio[Twilio]
  end

  subgraph azure [Azure]
    FunctionApp[Azure Function - webhook]
    WebhookFn[maroon1.Functions]
    AppService[App Service - Linux container]
    API[maroon1 API]
    AppConfig[App Configuration]
    KV[Key Vault]
    ACR[Container Registry]
    SQL[(Azure SQL + Dapper)]
    Blob[Blob Storage]
    Foundry[Microsoft Foundry - TBD]
  end

  subgraph delivery [Delivery]
    GH[GitHub Actions]
  end

  Twilio -->|HTTPS webhooks| FunctionApp
  FunctionApp --> WebhookFn
  AppService --> API
  API --> AppConfig
  AppConfig --> KV
  API --> SQL
  API --> Blob
  API -->|chat completions| Foundry
  GH -->|build, push image| ACR
  ACR -->|pull| AppService
  GH -->|deploy| AppService
  GH -->|zip deploy| FunctionApp
```

## Webhook layer (`functions/`)

- **Style:** Azure Functions **.NET isolated** worker (`functions/Maroon1.Functions`).
- **Staging host:** existing Flex Consumption app in `rg-maroon1-staging` (see [environments/staging.md](environments/staging.md) for the current hostname and `POST /api/webhook` URL).
- **Deploy:** [`.github/workflows/deploy-function-staging.yml`](../.github/workflows/deploy-function-staging.yml) on push to `develop` (OIDC; repository variables `AZURE_CLIENT_ID`, `AZURE_TENANT_ID`, `AZURE_SUBSCRIPTION_ID`). Federated credential subject: `repo:<org>/maroon1:ref:refs/heads/develop`.
- **Configuration:** `AddMaroon1Configuration()` from [`lib/Maroon1.Configuration`](../lib/Maroon1.Configuration/) (optional `appsettings.develop.json`, Azure App Configuration + Key Vault). Loads unlabeled key-values and label `staging`; staging wins when the same key exists under both. No `AzureAppConfiguration:Label` app setting required.
- **SQL logging:** When `ConnectionStrings:Maroon1` is present, each `POST /api/webhook` persists the raw body and request metadata to `WebhookRequestLogs` via **Dapper** ([`lib/Maroon1.Persistence`](../lib/Maroon1.Persistence/)). Functions startup applies [`db/scripts/`](../db/scripts/) (including webhook logs and subscribers).
- **Response:** JSON acknowledgement with `correlationId`, `persisted`, optional `logId` / `persistenceError`, and `sms` pipeline result. Twilio form posts are signature-validated when `Twilio:AuthToken` is set.
- **Foundry test:** `POST /api/agent/test` forwards a JSON `question` to Foundry via [`lib/Maroon1.Agent`](../lib/Maroon1.Agent/) and returns the agent `answer` (configuration placeholders `TBD` until App Configuration is set — [AGENT-FOUNDRY.md](AGENT-FOUNDRY.md)).
- **Web auth:** `POST /api/auth/register` and `POST /api/auth/login` (Subscriber phone + password, JWT). OpenAPI at `GET /api/swagger.json` (UI `/api/swagger/ui`). Browser CORS: host `Host.CORS` / `func start --cors`, plus worker [`WebCorsMiddleware`](../functions/Maroon1.Functions/Auth/WebCorsMiddleware.cs) and explicit `OPTIONS` functions on `auth/register`, `auth/login`, `chat/messages`, and `agent/test` ([`WebCorsOptions`](../functions/Maroon1.Functions/Auth/WebCorsOptions.cs); local Vite origins plus optional `Web:Origin`). Set `Auth:JwtSigningKey`; `Subscribers` is created by the Functions schema migrator.
- **Web chat queue:** `POST /api/chat/messages` accepts the inbound `Messages` row and a `ChatWorkItems` row, then returns. It does not wait on Foundry. Timer `ChatProcessWork` (`0 */5 * * * *`) dequeues up to 5 items and runs `AgentChatService`. `GET /api/chat/messages` returns the transcript plus `pending` queued/processing items. The SPA polls GET every 60 seconds until a reply appears. SMS inbound stays synchronous on the webhook.
- **SPA:** [`web/`](../web/) TanStack Start; generated TanStack Query client from the Functions OpenAPI snapshot.
- **Timeouts (Flex Consumption):** HTTP responses are capped at **230 seconds** by Azure Load Balancer (why Send must not wait on Foundry). Invocation `functionTimeout` is **30 minutes** ([`host.json`](../functions/Maroon1.Functions/host.json)). The app **scales to zero**; cold start after idle is expected. Do **not** set Flex always-ready instances, App Service Always On, or a keep-alive ping. HTTP and the timer scale independently; the 60-second GET is the client waiting for a reply, not a way to hold instances warm.

## Web layer (`web/`)

- **Stack:** TanStack Start, Tailwind CSS, TanStack Query, Hey API codegen from [`web/openapi.json`](../web/openapi.json).
- **Routes:** `/`, `/login`, `/register`, `/terms`, `/privacy` (legal copy is placeholder).
- **Hosting:** local `npm run dev` only in this slice.

## API layer (`api/`)

- **Style:** ASP.NET Core Minimal APIs — endpoints defined in `Program.cs` and future extension classes.
- **Startup configuration:** `AddMaroon1Configuration()` loads optional `appsettings.develop.json`, then connects to Azure App Configuration when `AzureAppConfiguration:Endpoint` is set (see [Configuration](#configuration--secrets)).
- **Responsibilities (chat MVP, planned):**
  - Twilio SMS webhook signature validation ([TWILIO-SMS.md](TWILIO-SMS.md))
  - Idempotent inbound processing via `TwilioMessageSid`
  - **Subscriber** lookup and message persistence ([DATA-MODEL.md](DATA-MODEL.md))
  - **Agent** client to Foundry chat completions ([AGENT-FOUNDRY.md](AGENT-FOUNDRY.md))
  - Outbound Twilio REST SMS and structured logging

## Data & object storage

- **Azure SQL:** Subscribers, Conversations, Messages; **Dapper** repositories; schema via SQL scripts in `db/scripts/` (see [DATA-MODEL.md](DATA-MODEL.md), [DECISIONS.md](DECISIONS.md)).
- **Azure Blob Storage:** non-relational binaries and large JSON archives; access via managed identity from the API (chat MVP optional).

## Background processing

Web agent turns use a SQL queue plus the Functions timer `ChatProcessWork` (every 5 minutes). **Hangfire** is still unused—see [ROADMAP.md](ROADMAP.md).

## Configuration & secrets

- **Canonical store:** Azure App Configuration holds keys, connection strings, and third-party secrets (often as Key Vault references).
- **Local:** Set the App Configuration store URL in [`api/appsettings.develop.json`](../api/appsettings.develop.json) or [`functions/Maroon1.Functions/appsettings.develop.json`](../functions/Maroon1.Functions/appsettings.develop.json). The file is optional at runtime; when `Endpoint` is empty **or App Configuration cannot be reached** (optional provider), the process continues on local `appsettings` and environment variables. A hard fail here kills the isolated Functions worker before HTTP routes (including `OPTIONS`) are indexed.
- **Local web + Functions against staging:** Sign in with `az login` as the SQL Entra admin. Run [`infra/staging/allow-dev-sql.ps1`](../infra/staging/allow-dev-sql.ps1) so public access is enabled and this workstation’s public IPv4 (plus Azure services) is allowed; the inventory generator does not change firewall rules. Then [`functions/Maroon1.Functions/start-local.ps1`](../functions/Maroon1.Functions/start-local.ps1) (clears `AZURE_CLIENT_ID` so the host uses CLI credentials, not the function’s user-assigned identity). Host storage is identity-based against `stmaroon1staging` (`AzureWebJobsStorage__*ServiceUri` in [`local.settings.json.example`](../functions/Maroon1.Functions/local.settings.json.example)); do not use Azurite or an account key. Point [`web/.env`](../web/.env.example) at `http://localhost:7071`. `ConnectionStrings:Maroon1` stays in Key Vault as `Authentication=Active Directory Default`; do not copy it into gitignored settings. The first successful local start applies pending `db/scripts/` to staging. The signed-in user needs Storage Blob Data Owner, Storage Queue Data Contributor, Storage Table Data Contributor, and Storage Account Contributor on that account (same roles the Functions host uses).
- **Authentication to App Configuration:** `DefaultAzureCredential` (local: Azure CLI, Visual Studio, or other dev credentials; Azure: managed identity on App Service).
- **Deployed environments:** Prefer environment variables or App Service settings for `AzureAppConfiguration__Endpoint`; avoid baking environment-specific URLs into the container image.
- **Never** commit real secrets to git. The App Configuration endpoint URL is not secret; credentials are obtained via Azure identity.

### Startup today vs. dynamic environments

The current bootstrap is **static**: one configured App Configuration endpoint per process at startup. **Agentic startup in dynamic environments** (e.g. discovering the right store, labels, or Foundry project at run time) is not implemented yet—that is an explicit follow-up.

## Container build & deployment

1. **GitHub** hosts source; **GitHub Actions** runs CI on `main` and pull requests.
2. **Docker** image built from root `Dockerfile`; image pushed to **ACR** (workflow to be added).
3. **Azure App Service** pulls from ACR and runs the Linux container on port **8080**.

Environment-specific workflow jobs (dev/staging/prod), Azure OIDC, and ACR login will be added when subscription and naming are finalized.

Staging resource names, locations, and role-assignment status are listed in [environments/staging.md](environments/staging.md). `infra/staging/run.ps1` regenerates that page from the live resource group.

## Microsoft Foundry (planned)

Foundry is the intended home for **agentic** capabilities that go beyond synchronous webhook handling (e.g. multi-step reasoning, tool use against Twilio or internal APIs). Boundaries between the **Functions webhook edge**, the Minimal API on App Service, and Foundry-hosted agents are TBD; likely the function remains the public Twilio callback URL while richer orchestration evolves behind shared App Configuration keys.

## Testing (`api.tests/`)

- **Unit tests** against libraries and pure logic as they are extracted from `Program.cs`.
- **Integration tests** (future): `WebApplicationFactory<Program>` for HTTP endpoints; test containers or emulators for SQL and storage when those dependencies exist.

## Security notes (future work)

- Validate Twilio request signatures on every webhook route.
- Use least-privilege managed identities for App Configuration, Key Vault, SQL, Blob, and ACR pull.
- Prefer signature validation over IP allow lists for Twilio traffic.