# maroon1 web

TanStack Start SPA for Subscriber **phone + password** login/register. API calls go to Azure Functions via a client generated from OpenAPI (`npm run codegen`).

## Local

Local Functions should talk to **staging** App Configuration, Key Vault, and SQL as your Entra account. The SPA should call `http://localhost:7071`, not the deployed function.

```bash
az login
./infra/staging/allow-dev-sql.ps1
# Re-run the firewall script if your public IPv4 changes. ./infra/staging/allow-dev-sql.ps1 -Remove deletes the workstation rule.

cd functions/Maroon1.Functions
./start-local.ps1

cd web
cp .env.example .env
npm install
npm run codegen
npm run dev
```

Default: `http://localhost:3000`. `VITE_FUNCTIONS_BASE_URL` must be `http://localhost:7071`. CORS already allows that origin.

`start-local.ps1` clears `AZURE_CLIENT_ID` (and related vars) so `DefaultAzureCredential` uses Azure CLI, then starts the host. Timer and host state use staging storage `stmaroon1staging` via identity URIs (no Azurite). Do not copy `ConnectionStrings:Maroon1` into `local.settings.json`; Functions loads it from App Configuration (Key Vault reference) after `az login`. Startup applies `db/scripts/` against **staging** `Maroon1` when that connection string resolves.

Copy `functions/Maroon1.Functions/local.settings.json.example` to `local.settings.json` if the host file is missing. `Auth:JwtSigningKey` comes from App Configuration.

## OpenAPI / codegen

- Live document: `GET http://localhost:7071/api/swagger.json` (UI: `/api/swagger/ui`)
- Snapshot: [`openapi.json`](./openapi.json)
- `npm run openapi:pull` — refresh snapshot from a running function host
- `npm run codegen` — Hey API + TanStack Query (`src/client/`)

## Routes

| Path | Page |
|------|------|
| `/` | Chat (signed in) or welcome (signed out) |
| `/login` | Log in |
| `/register` | Register (accepts Terms + Privacy) |
| `/terms` | Placeholder Terms of Service |
| `/privacy` | Placeholder Privacy Policy |
