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

## Staging static website

A one-user test build is hosted on Azure Storage static website `stmaroon1web`:

- Site: `https://stmaroon1web.z13.web.core.windows.net/`
- API: staging Function `https://func-maroon1-stg-hwgrdqgddxh5f0b9.eastus-01.azurewebsites.net`
- CORS origin: App Configuration `Web:Origin` (label `staging`) plus Function host CORS

Rebuild and upload:

```powershell
./infra/staging/deploy-web-static.ps1
```

The production build uses TanStack Start SPA mode so Storage can serve `index.html` for `/` and as the 404 document for client routes such as `/login`.

Set `Auth:JwtSigningKey` (32+ characters) plus `ConnectionStrings:Maroon1`. Functions startup applies `db/scripts/` (including `Subscribers`) when the connection string is set.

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
