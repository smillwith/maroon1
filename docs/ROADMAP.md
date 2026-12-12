# Roadmap — SMS chat MVP

Phased delivery for **Subscriber** SMS chat with **Twilio** and a Foundry-backed **Agent**. Decisions: [DECISIONS.md](DECISIONS.md). Product summary: [CHAT.md](CHAT.md).

## Phase 0 — Documentation (current)

- Domain docs, data model sketch, Twilio and Agent designs, ADRs.
- No production webhook or SQL code in API yet.

## Phase 1 — SQL + Dapper

| Deliverable | Notes |
|-------------|--------|
| `db/scripts/` | Initial schema: `Subscribers`, `Conversations`, `Messages` |
| Connection registration | `ConnectionStrings:Maroon1` |
| Dapper repositories | `ISubscriberRepository`, `IConversationRepository`, `IMessageRepository` |
| Tests | Repository integration tests against local/test SQL when available |
| Optional | Seed or admin path to create Subscribers |

**Exit criteria:** Can insert and query Subscribers and Messages by phone and conversation without Twilio.

## Phase 2 — Twilio inbound + outbound

| Deliverable | Notes |
|-------------|--------|
| `POST /webhooks/twilio/sms` | Signature validation |
| Idempotency | `TwilioMessageSid` uniqueness |
| Outbound REST | Send SMS after handler logic (Agent stub or echo TBD for interim) |
| Local dev docs | ngrok + Twilio console |

**Exit criteria:** Real SMS round-trip with logging; unknown Subscriber policy implemented or explicitly stubbed.

## Phase 3 — Foundry Agent

| Deliverable | Notes |
|-------------|--------|
| `IAgentClient` | Chat completions against Foundry / Azure OpenAI endpoint |
| Webhook pipeline | Load context → Agent → persist outbound → SMS |
| Configuration | App Configuration keys documented in [AGENT-FOUNDRY.md](AGENT-FOUNDRY.md) |
| Tests | Fake Agent in integration tests |

**Exit criteria:** Subscriber receives model-generated reply based on recent SQL history.

## Phase 4 — Hardening and operations

- Subscriber **authentication** (mechanism TBD).
- Context window tuning, observability (metrics, structured logs).
- `GET /ready` SQL check in deployed environments (align with staging plan).
- Error SMS copy, rate limits, monitoring.

## Later

| Item | Notes |
|------|--------|
| **Hangfire** | Background jobs (retries, digest, scheduled messages)—requirements TBD |
| **SPA harness** | HTTP UI to simulate chat without SMS—optional |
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