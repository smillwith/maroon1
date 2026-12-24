# Roadmap — SMS chat MVP

Phased delivery for **Subscriber** SMS chat with **Twilio** and a Foundry-backed **Agent**. Decisions: [DECISIONS.md](DECISIONS.md). Product summary: [CHAT.md](CHAT.md).

## Phase 0 — Documentation

- Domain docs, data model sketch, Twilio and Agent designs, ADRs.

## Phase 1 — SQL + Dapper (in progress)

| Deliverable | Status |
|-------------|--------|
| Staging deploy (`main`) | Done — [deploy-function-staging.yml](../.github/workflows/deploy-function-staging.yml), [deploy-web-staging.yml](../.github/workflows/deploy-web-staging.yml) |
| `db/scripts/001_create_webhook_request_logs.sql` | Done — audit table for raw webhook ingress |
| `lib/Maroon1.Persistence` | Done — Dapper + `ConnectionStrings:Maroon1` |
| Webhook SQL logging (`POST /api/webhook`) | Done — body + metadata in `WebhookRequestLogs` |
| Chat schema (`Conversations`, `Messages`, `AgentRequestLogs`) | Done — scripts `003`–`005`; accepted transcript vs raw agent logs |
| Subscriber / conversation / message repositories | Done — plus `IChatStore` (last 20, lazy conversation) |
| Repository integration tests | Planned (in-memory `IChatStore` tests exist) |

**Exit criteria:** Can insert and query Subscribers and Messages by phone and conversation without Twilio. **Staging check:** Postman `POST` to the function webhook URL returns `persisted: true` after the script and connection string are in place (see [environments/staging.md](environments/staging.md#verify-webhook-sql-logging)).

## Phase 2 — Twilio inbound + outbound

| Deliverable | Notes |
|-------------|--------|
| `POST /api/webhook` Twilio form | Done — signature validation when `Twilio:AuthToken` is set |
| Idempotency | Done — `TwilioMessageSid` uniqueness |
| Outbound REST | Done — Twilio Messages API after accepted Agent reply |
| Local dev docs | ngrok + `Twilio:WebhookBaseUrl` ([TWILIO-SMS.md](TWILIO-SMS.md)) |

**Exit criteria:** Real SMS round-trip with logging; unknown Subscriber policy implemented or explicitly stubbed.

## Phase 3 — Foundry Agent (in progress)

| Deliverable | Status |
|-------------|--------|
| `IAgentConversationClient` + `Agent:*` config | Done — [`lib/Maroon1.Agent`](../lib/Maroon1.Agent/); `TBD` placeholders until App Configuration is set |
| `POST /api/agent/test` | Done — single-question conversation smoke test on staging function |
| SMS `IAgentClient` with SQL history | Done — `AgentChatService` (reuse Foundry ids or recap + last 20) |
| Webhook pipeline | Done — persist inbound → Agent → persist accepted outbound → SMS |
| Tests | Done — fake Agent / chat store / Twilio signature unit tests |

**Exit criteria:** Subscriber receives model-generated reply based on recent SQL history. **Staging check:** `POST /api/agent/test` with `question` returns `answer` after `Agent:ProjectEndpoint` and `Agent:AgentName` are configured ([AGENT-FOUNDRY.md](AGENT-FOUNDRY.md)).

## Phase 4 — Hardening and operations

- Subscriber **authentication**: web phone+password JWT done; SMS enrollment still TBD.
- Context window tuning, observability (metrics, structured logs).
- `GET /ready` SQL check in deployed environments (align with staging plan).
- Error SMS copy, rate limits, monitoring.

## Later

| Item | Notes |
|------|--------|
| **Hangfire** | Background jobs (retries, digest, scheduled messages)—requirements TBD |
| **SPA harness** | Chat UI first pass: signed-in home, last 20 messages, 1000-char composer |
| **Blob archive** | Raw webhook payloads or exports |
| **Foundry agents** | Tool-use and orchestration beyond chat completions |

## Dependency overview

```mermaid
flowchart LR
  P0[Phase_0_Docs]
  P1[Phase_1_SQL_Dapper]
  P2[Phase_2_Twilio]
  P3[Phase_3_Agent]
  P4[Phase_4_Hardening]
  P0 --> P1
  P1 --> P2
  P2 --> P3
  P3 --> P4
```

Implementation checklist for phases 1–3: `.cursor/plans/chat_mvp_twilio_first.plan.md`.