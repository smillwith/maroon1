Place agent avatar PNG files here (served at `/agents/…` by the Vite dev server and static web deploy).

| File | Chat agent id |
|------|----------------|
| `agent1.png` | `agent1` |
| `agent2.png` | `agent2` |

The API returns paths like `/agents/agent1.png`, which the browser loads from this SPA host. Set optional **`Chat:AgentSchemaLocation`** only if files are served from somewhere else (e.g. blob URL).