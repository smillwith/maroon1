# maroon1

Central **Twilio** SMS chat service for **Subscribers** and an Azure Foundry-backed **Agent**. This monorepo includes a .NET Minimal API, tests, documentation, Docker image, and GitHub Actions CI.

**Chat MVP:** [docs/CHAT.md](docs/CHAT.md) · **Roadmap:** [docs/ROADMAP.md](docs/ROADMAP.md)

## What's in the repo

| Component | Location |
|-----------|----------|
| API | [`api/`](api/) — ASP.NET Core Minimal API (`net10.0`) |
| Webhook function | [`functions/`](functions/) — Azure Functions isolated worker (webhook, auth, OpenAPI) |
| Web | [`web/`](web/) — TanStack Start (login, register, Terms, Privacy) |
| Shared libraries | [`lib/`](lib/) — configuration + Dapper persistence |
| SQL scripts | [`db/scripts/`](db/scripts/) — embedded in Persistence; Functions startup applies once per database |
| Tests | [`api.tests/`](api.tests/), [`lib/Maroon1.Persistence.Tests/`](lib/Maroon1.Persistence.Tests/) — xUnit |
| Docs | [`docs/OVERVIEW.md`](docs/OVERVIEW.md) (index), [`docs/CHAT.md`](docs/CHAT.md), [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) |
| Container | [`Dockerfile`](Dockerfile) — Linux image for Azure App Service |
| CI | [`.github/workflows/ci.yml`](.github/workflows/ci.yml) |
| Staging deploy (function + web) | [`deploy-function-staging.yml`](.github/workflows/deploy-function-staging.yml), [`deploy-web-staging.yml`](.github/workflows/deploy-web-staging.yml) (`main`) |

## Planned stack

- **Webhooks (staging):** .NET 10 **Azure Functions** (Flex Consumption) — see [staging inventory](docs/environments/staging.md) for the `POST /api/webhook` URL
- **Runtime:** .NET 10 in **Docker** on **Azure App Service** (Linux containers from **ACR**)
- **Configuration:** **Azure App Configuration** (+ Key Vault) for all keys, connection strings, and third-party secrets
- **Data:** **Azure SQL** + **Dapper**; **Azure Blob Storage** for artifacts (TBD)
- **Agents:** **Microsoft Foundry** (integration TBD)
- **Delivery:** **GitHub** + **GitHub Actions** → ACR → App Service

Local App Configuration endpoint: set `AzureAppConfiguration:Endpoint` in [`api/appsettings.develop.json`](api/appsettings.develop.json) (see [`docs/OVERVIEW.md`](docs/OVERVIEW.md#configuration)).

## Prerequisites

- [.NET SDK 10](https://dotnet.microsoft.com/download) or compatible version
- Docker (optional, for container builds)

## Quick start

```bash
dotnet restore maroon1.slnx
dotnet build maroon1.slnx
dotnet test maroon1.slnx
dotnet run --project api/Maroon1.Api.csproj
```

Web SPA (`web/`): `npm install && npm run codegen && npm run dev` (Functions on port 7071).

Then open `https://localhost:5xxx/` (see console output) or call:

- `GET /` — service metadata
- `GET /health` — health check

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