# maroon1 web

TanStack Start SPA for Subscriber **phone + password** login/register. API calls go to Azure Functions via a client generated from OpenAPI (`npm run codegen`).

## Local

```bash
cp .env.example .env
npm install
npm run codegen
npm run dev
```

Default: `http://localhost:3000`. Functions should be running on `http://localhost:7071` (`VITE_FUNCTIONS_BASE_URL`).

Copy `functions/Maroon1.Functions/local.settings.json.example` to `local.settings.json`. Functions worker CORS allows `http://localhost:3000` (and optional `Web:Origin` in App Configuration).

Set `Auth:JwtSigningKey` (32+ characters) plus `ConnectionStrings:Maroon1`. Functions startup applies `db/scripts/` (including `Subscribers`) when the connection string is set.

## Staging static website

The staging UI is hosted on Azure Storage static website account **`stmaroon1web`**:

- Site: `https://stmaroon1web.z13.web.core.windows.net/`
- API: `https://func-maroon1-stg-hwgrdqgddxh5f0b9.eastus-01.azurewebsites.net` (baked in at build via `VITE_FUNCTIONS_BASE_URL`)

Production builds use **TanStack Start SPA mode** (`web/vite.config.ts`) so Storage can serve `index.html` for `/` and as the 404 document (client routes like `/login`, `/agents`, `/chat/agent1`).

**CI:** push to `main` (e.g. merge) runs [`.github/workflows/deploy-web-staging.yml`](../.github/workflows/deploy-web-staging.yml) — build `web/`, then `az storage blob upload-batch` to container `$web` using the same GitHub OIDC app as the Functions deploy. That identity needs **Storage Blob Data Contributor** on `stmaroon1web`.

**Manual deploy** (Azure CLI signed in):

```powershell
./infra/staging/deploy-web-static.ps1
```

**One-time Azure setup** (already done for staging): storage account with static website (`index.html` + `404` → `index.html`), public blob access for `$web`, Function host CORS + App Configuration `Web:Origin` (label `staging`) including the storage site origin.

## OpenAPI / codegen

- Live document: `GET http://localhost:7071/api/swagger.json` (UI: `/api/swagger/ui`)
- Snapshot: [`openapi.json`](./openapi.json)
- `npm run openapi:pull` — refresh snapshot from a running function host
- `npm run codegen` — Hey API + TanStack Query (`src/client/`)

## Routes

| Path | Page |
|------|------|
| `/` | Welcome; signed-in users redirect to agents or last chat |
| `/agents` | Choose a chat agent (ShadCN-style cards; avatars from `public/agents`) |
| `/chat/$agentId` | Chat with the selected agent |
| `/login` | Log in |
| `/register` | Register (accepts Terms + Privacy) |
| `/terms` | Placeholder Terms of Service |
| `/privacy` | Placeholder Privacy Policy |
