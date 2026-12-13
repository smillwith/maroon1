---
name: Staging Azure deploy
overview: Manually provision a staging resource stack in Azure, connect GitHub Actions to Azure via OIDC, add minimal app code for App Configuration labels and SQL readiness, and deploy the existing containerized API on push to a new `staging` branch.
todos:
  - id: azure-manual
    content: Execute A1–A8 manual Azure provisioning in rg-maroon1-staging (ACR, App Config+KV, SQL, Blob, App Service MI/RBAC, GitHub OIDC)
    status: pending
  - id: branch-staging
    content: Create staging branch; align ci.yml for develop PRs; document promote develop → staging
    status: pending
  - id: code-appconfig-label
    content: Add AzureAppConfiguration:Label support in Maroon1ConfigurationExtensions + docs/schema
    status: pending
  - id: code-ready-sql
    content: Add SQL health check and GET /ready when ConnectionStrings:Maroon1 is configured
    status: pending
  - id: workflow-deploy
    content: Add .github/workflows/deploy-staging.yml (test, build/push ACR, deploy Web App for Containers)
    status: pending
  - id: docs-runbook
    content: Write docs/DEPLOYMENT-STAGING.md and link from ARCHITECTURE.md
    status: pending
isProject: false
---

# Staging deploy plan (manual Azure + GitHub Actions)

## Target outcome

Pushing (or merging) to `**staging**` runs CI, builds the image from [`Dockerfile`](Dockerfile), pushes to **ACR**, updates **App Service (Linux container)**, and serves the stub API with:

- `GET /health` — process liveness (unchanged)
- `GET /ready` — includes **Azure SQL** connectivity when `ConnectionStrings:Maroon1` is present
- Settings/secrets from **Azure App Configuration** (label `**staging`**) via existing [`AddMaroon1Configuration()`](api/Configuration/Maroon1ConfigurationExtensions.cs)

**Out of scope this round:** Twilio, Microsoft Foundry, Blob usage in code (Blob account provisioned and documented only), IaC in repo, production/`main` CD.

```mermaid
flowchart LR
  subgraph github [GitHub]
    StagingBranch[staging branch]
    GHA[deploy-staging workflow]
  end
  subgraph azure [Azure staging RG]
    ACR[ACR]
    App[App Service container]
    AppCfg[App Configuration]
    KV[Key Vault]
    SQL[(Azure SQL)]
    Blob[Blob Storage]
  end
  StagingBranch --> GHA
  GHA -->|OIDC push image| ACR
  GHA -->|set container image| App
  App --> AppCfg
  AppCfg --> KV
  App -->|ready check| SQL
  ACR -->|pull AcrPull MI| App
```

---

## Naming and layout (adjust to your org standards)

Use one resource group, e.g. `**rg-maroon1-staging**` in a single region (e.g. `eastus2`).

| Resource | Suggested name | SKU / notes |
|----------|----------------|-------------|
| ACR | `maroon1stagingacr` | Basic; admin user **off** |
| App Service plan | `asp-maroon1-staging` | Linux, B1 (staging) |
| Web app | `app-maroon1-api-staging` | Web App for **Containers**; port **8080** |
| App Configuration | `appcfg-maroon1-staging` | Standard if Key Vault refs needed |
| Key Vault | `kv-maroon1-stg-<unique>` | RBAC enabled |
| SQL server + DB | `sql-maroon1-staging` / `maroon1` | Small tier; firewall + Azure services |
| Storage (Blob) | `stmaroon1staging<unique>` | LRS; no code wiring yet |

---

## Part A — Manual Azure steps (order matters)

### A1. Resource group and identity baseline

1. Create `**rg-maroon1-staging**`.
2. Record **subscription ID** and **tenant ID** (needed for GitHub OIDC).

### A2. Container registry (required)

1. Create **ACR** in the RG.
2. Note login server: `maroon1stagingacr.azurecr.io`.
3. **Do not** enable admin user; pulls will use App Service managed identity.

### A3. Key Vault + App Configuration

1. Create **Key Vault** (RBAC).
2. Create **App Configuration** store.
3. Enable **system-assigned managed identity** on the App Configuration store.
4. Grant that identity **Key Vault Secrets User** on the vault (required for Key Vault references stored *in* App Configuration).

### A4. Secrets and App Configuration keys (label: `staging`)

1. In Key Vault, create secret `**SqlConnectionString**` (SQL auth or future Azure AD — SQL auth is simplest for first ping).
2. In App Configuration, create Key Vault reference key `**ConnectionStrings:Maroon1**` pointing at that secret, with label `**staging**`.
3. Add non-secret keys with label `**staging**` as needed, e.g.:
   - `Environment:Name` = `staging` (optional; for `/` payload later)
4. Do **not** put the App Configuration endpoint in App Configuration itself; that stays on App Service (below).

### A5. Azure SQL

1. Create **SQL server** and database `**maroon1`** (minimal SKU).
2. Set firewall: allow **Azure services**; restrict public access per your policy.
3. Store connection string in Key Vault (A4).

### A6. Blob storage (present, unused by API)

1. Create storage account + default container (e.g. `artifacts`).
2. Optionally add App Config key `**Storage:BlobServiceUri**` (label `staging`) for later — no API changes this round.

### A7. App Service (Linux container)

1. Create **Linux** plan + **Web App for Containers**.
2. **Container settings (initial manual smoke test, before Actions):** image can be a placeholder; Actions will overwrite on first deploy.
3. App settings (application settings):
   | Setting | Value |
    |---------|--------|
    | `ASPNETCORE_ENVIRONMENT` | `Staging` |
    | `AzureAppConfiguration__Endpoint` | `https://<appcfg>.azconfig.io` |
    | `AzureAppConfiguration__Label` | `staging` |
4. Enable **system-assigned managed identity** on the web app.
5. RBAC on the web app identity:
   - **AcrPull** on ACR
   - **App Configuration Data Reader** on the App Configuration store
6. **Networking:** ensure outbound access to App Configuration, SQL, and ACR (default public endpoints are fine for first stub; private endpoints are a later hardening pass).
7. Configure container: port **8080**, continuous deploy off (GitHub drives image tag).

### A8. GitHub ↔ Azure OIDC (no long-lived client secrets)

1. In Entra ID, register app (or reuse) for GitHub Actions, e.g. `**github-maroon1-staging**`.
2. Add **federated credential**:
   - Issuer: `https://token.actions.githubusercontent.com`
   - Subject: `repo:<org>/maroon1:ref:refs/heads/staging` (tighten to environment later if desired)
3. Grant the app’s service principal on `**rg-maroon1-staging**`:
   - **Contributor** (simplest for first deploy), or a custom role limited to ACR push + Web App deploy.
4. In GitHub repo **Settings → Secrets and variables → Actions** (repository variables, not secrets):
   - `AZURE_CLIENT_ID`
   - `AZURE_TENANT_ID`
   - `AZURE_SUBSCRIPTION_ID`
   - `AZURE_ACR_NAME` (e.g. `maroon1stagingacr`)
   - `AZURE_WEBAPP_NAME` (e.g. `app-maroon1-api-staging`)

Optional: GitHub **Environment** named `staging` with required reviewers; workflow uses `environment: staging` for deployments.

---

## Part B — Repository / branch workflow

1. Create long-lived branch `**staging**` from `**develop**` (after foundation work is merged, or from current feature branch policy you prefer).
2. Document promotion flow in new doc:
   - Feature → `develop` (CI only)
   - `develop` → `staging` (merge triggers deploy)
3. Align [`ci.yml`](.github/workflows/ci.yml) with your branching model (today it only lists `main`): add `**develop**` (and optionally `staging`) for build/test on PRs so staging deploy is not the only quality gate.

---

## Part C — Code changes

### C1. App Configuration label for staging

Extend [`Maroon1ConfigurationExtensions.cs`](api/Configuration/Maroon1ConfigurationExtensions.cs) to read optional `**AzureAppConfiguration:Label**` and apply it when connecting:

```csharp
.Connect(new Uri(endpoint), credential)
.Select(KeyFilter.Any, label) // label from config, or LabelFilter.Null if empty
```

Document keys in [`docs/OVERVIEW.md`](docs/OVERVIEW.md) and [`appsettings.json`](api/appsettings.json) schema (`Label` optional).

### C2. SQL readiness (`/ready`)

In [`api/Program.cs`](api/Program.cs) and [`Maroon1.Api.csproj`](api/Maroon1.Api.csproj):

- Add `**AspNetCore.HealthChecks.SqlServer**` (or `Microsoft.Extensions.Diagnostics.HealthChecks` + `Microsoft.Data.SqlClient`).
- Register SQL health check **only if** `ConnectionStrings:Maroon1` is non-empty (so local dev without SQL still works).
- Map `**/ready**` with predicate for the SQL check; keep `**/health**` lightweight (no DB).

### C3. Staging config file (optional)

Add [`api/appsettings.Staging.json`](api/appsettings.Staging.json) with logging defaults only — no secrets; App Service env vars supply App Config endpoint/label.

### C4. Tests

- Unit test: configuration extension behavior can stay minimal; add one test that `/ready` registration does not break host build when connection string absent (integration test via `WebApplicationFactory` is ideal follow-up).
- Ensure `dotnet test` passes in CI before deploy job runs.

---

## Part D — GitHub Actions: `deploy-staging.yml`

New workflow [`.github/workflows/deploy-staging.yml`](.github/workflows/deploy-staging.yml):

| Trigger | `push` to `staging` |
|---------|---------------------|
| Permissions | `id-token: write`, `contents: read` |

**Jobs:**

1. **build-and-test** — same as CI: `dotnet restore/build/test` on `maroon1.slnx`.
2. **deploy** (needs job 1, `environment: staging` optional):
   - `azure/login@v2` with OIDC variables
   - `az acr login` or `docker/login` via AAD
   - `docker build` + `docker push` tags: `:<git-sha>` and `:staging-latest`
   - Deploy to Web App:
     - `azure/webapps-deploy@v3` with `images: <acr>.azurecr.io/maroon1-api:<sha>`, **or**
     - `az webapp config container set` + `az webapp restart`

Pin image name in workflow (e.g. `maroon1-api`) consistently with `docker build -t`.

**First-run checklist:** after workflow succeeds, hit `https://<webapp>.azurewebsites.net/health` and `/ready`.

---

## Part E — Documentation deliverable

Add **[`docs/DEPLOYMENT-STAGING.md`](docs/DEPLOYMENT-STAGING.md)** containing:

- Copy-pasteable `**az**` command sequences for A1–A8 (or Portal checklist equivalent)
- RBAC matrix (who needs which role)
- App Configuration key/label table for `staging`
- GitHub variables and federated credential subject line
- Troubleshooting: ACR pull failures (MI), App Config 403 (Data Reader), `/ready` failing (SQL firewall or missing KV ref), container port mismatch

Update [`docs/ARCHITECTURE.md`](docs/ARCHITECTURE.md) deployment section to point at this runbook.

---

## Verification checklist

| Step | Check |
|------|--------|
| Local | `dotnet test`; run API with develop.json endpoint + label optional |
| Azure MI | Web app can pull from ACR and read App Configuration |
| Config | Keys resolve under label `staging`; SQL connection string present |
| Deploy | Push to `staging` updates image and app responds |
| Endpoints | `/health` 200; `/ready` 200 when SQL reachable |

---

## Risks / follow-ups (not blocking stub)

- **Contributor** on RG for GitHub SP is broad; narrow roles after first green deploy.
- SQL **public endpoint** + SQL auth is acceptable for stub; move to Azure AD auth + private networking later.
- **Foundry / Blob / Twilio** wired in subsequent iterations.
- **Agentic dynamic App Config discovery** remains future work per architecture doc.