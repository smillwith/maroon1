# maroon1

Central **Twilio** wrapper and **webhook processing** service. This repository is a monorepo foundation: a .NET Minimal API, unit test project, documentation, Docker image, and GitHub Actions CI.

## What's in the repo

| Component | Location |
|-----------|----------|
| API | [`api/`](api/) — ASP.NET Core Minimal API (`net10.0`) |
| Tests | [`api.tests/`](api.tests/) — xUnit stub |
| Docs | [`docs/OVERVIEW.md`](docs/OVERVIEW.md), [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) |
| Container | [`Dockerfile`](Dockerfile) — Linux image for Azure App Service |
| CI | [`.github/workflows/ci.yml`](.github/workflows/ci.yml) |

## Planned stack

- **Runtime:** .NET 10, hosted in **Docker** on **Azure App Service** (Linux containers)
- **Configuration:** **Azure App Configuration** for settings and secrets
- **Data:** **Azure SQL** (TBD)
- **Delivery:** **GitHub** + **GitHub Actions** → Azure environments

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