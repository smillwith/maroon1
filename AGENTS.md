# Agent guide — maroon1

Monorepo for **maroon1**, **Subscriber** SMS chat via Twilio and a Foundry-backed **Agent** (implementation in progress per roadmap).

## Layout

- `api/` — .NET 10 Minimal API (`Maroon1.Api`), entrypoint `Program.cs`
- `functions/` — Azure Functions isolated worker (`Maroon1.Functions`): Twilio SMS `POST /api/webhook`, auth `POST /api/auth/register` and `/api/auth/login`, OpenAPI `GET /api/swagger.json`
- `functions/Maroon1.Functions.Tests` — Twilio signature, SMS inbound, agent recap/reuse tests
- `lib/Maroon1.Agent.Tests` — Foundry prompt builder tests
- `web/` — TanStack Start SPA (chat after login, register, Terms, Privacy); generated TanStack Query client from OpenAPI
- `lib/Maroon1.Configuration` — shared App Configuration bootstrap
- `lib/Maroon1.Persistence` — Dapper SQL access (`WebhookRequestLogs`, `Subscribers`, `Conversations`, `Messages`, `AgentRequestLogs`); Functions startup applies `db/scripts/`
- `lib/Maroon1.Persistence.Tests` — xUnit tests for SQL script batching, embedding, and `IChatStore`
- `lib/Maroon1.Agent` — Foundry client (`AskAsync` / `InvokeAsync`); SMS uses `AgentChatService` on Functions
- `db/scripts/` — versioned SQL DDL; embedded in Persistence and applied once per database on Functions startup (`SchemaScripts`)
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
func start --cors http://localhost:3000,http://localhost:5173,http://127.0.0.1:3000,http://127.0.0.1:5173
# run from functions/Maroon1.Functions (not --csharp-isolated; that flag is not valid)
cd web && npm install && npm run codegen && npm run dev
docker build -t maroon1-api .
```

## Conventions

- **Platform + infra together:** Any change that depends on Azure resources, RBAC, managed identity, Storage queues/blobs, or Functions host binding settings must update **`infra/staging/`** (`run.ps1` phases, `Roles.ps1`, discover/helpers) and staging **workflows/docs** in the **same** change—not app code with manual `az` steps only. See [`.cursor/rules/infra-with-platform-changes.mdc`](.cursor/rules/infra-with-platform-changes.mdc). Jobs storage for Functions is **`jobsStorageAccount`** in inventory (from `AzureWebJobsStorage__*` on the function app), not catalog **`stmaroon1staging`**. **Identity pattern:** [docs/FLEX-JOBS-IDENTITY.md](docs/FLEX-JOBS-IDENTITY.md) — one user-assigned MI + four jobs-storage roles; never RBAC the system-assigned principal when `AzureWebJobsStorage__clientId` is set.
- Prefer minimal scope: extend `api/` incrementally; extract services when logic grows beyond trivial endpoints.
- **Twilio webhooks** hit the staging **Azure Function** (`func-maroon1-stg`); **App Service** + **ACR** remain the documented path for the containerized Minimal API.
- Target **App Configuration** for secrets/settings (`api/appsettings.develop.json` for local endpoint), **Azure SQL** / **Blob** / **Microsoft Foundry** per `docs/ARCHITECTURE.md`. Agentic dynamic startup: not yet implemented.
- **Twilio-first** SMS path remains the chat MVP; the **web** SPA is Subscriber phone+password auth ([DECISIONS.md](docs/DECISIONS.md)).
- **Subscriber** in code and SQL; **User** only as prose alias ([CHAT.md](docs/CHAT.md)).
- **Dapper** for SQL; versioned scripts in `db/scripts/` applied on Functions startup—**no Entity Framework** ([DATA-MODEL.md](docs/DATA-MODEL.md)). `IChatStore` appends accepted `Messages` only; raw agent attempts go to `AgentRequestLogs`.
- Target **ACR** + **App Service**, **App Configuration** for secrets (`api/appsettings.develop.json` for local endpoint), **Azure SQL** / **Blob** / **Foundry** per `docs/ARCHITECTURE.md`. Agentic dynamic startup: not yet implemented.
- No secrets in source; use configuration providers and documented env vars.
- CI: `.github/workflows/ci.yml`. Staging CD (function + web): `.github/workflows/deploy-function-staging.yml` and `deploy-web-staging.yml` on `main` (OIDC repo variables). Function deploy runs `infra/staging/run.ps1 -Phase roles` for async chat queue RBAC on the **jobs** storage account (see inventory **Jobs storage**).

## Cursor rules

See `.cursor/rules/` for file-specific and always-on project guidance.