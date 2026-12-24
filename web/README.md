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

## OpenAPI / codegen

- Live document: `GET http://localhost:7071/api/swagger.json` (UI: `/api/swagger/ui`)
- Snapshot: [`openapi.json`](./openapi.json)
- `npm run openapi:pull` — refresh snapshot from a running function host
- `npm run codegen` — Hey API + TanStack Query (`src/client/`)

## Routes

| Path | Page |
|------|------|
| `/` | Welcome; signed-in users redirect to agents or last chat |
| `/agents` | Choose a chat agent (ShadCN-style cards) |
| `/chat/$agentId` | Chat with the selected agent |
| `/login` | Log in |
| `/register` | Register (accepts Terms + Privacy) |
| `/terms` | Placeholder Terms of Service |
| `/privacy` | Placeholder Privacy Policy |
