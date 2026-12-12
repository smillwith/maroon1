---
name: Chat MVP Twilio first
overview: Implementation todos for Subscriber SMS chat phases 1–3 (SQL/Dapper, Twilio webhook, Foundry Agent client). Documentation lives in docs/; this plan tracks code work.
todos:
  - id: sql-scripts
    content: Add db/scripts/ 001+ for Subscribers, Conversations, Messages and indexes
    status: pending
  - id: dapper-wiring
    content: Add Dapper + SqlConnection factory; ConnectionStrings:Maroon1 registration
    status: pending
  - id: subscriber-repo
    content: Implement ISubscriberRepository (GetByPhoneNumber, Create)
    status: pending
  - id: conversation-repo
    content: Implement IConversationRepository (get or create active)
    status: pending
  - id: message-repo
    content: Implement IMessageRepository (insert, ExistsByTwilioMessageSid, recent list)
    status: pending
  - id: twilio-signature
    content: Add Twilio request signature validation helper/middleware
    status: pending
  - id: webhook-endpoint
    content: POST /webhooks/twilio/sms pipeline with idempotency
    status: pending
  - id: twilio-outbound
    content: ITwilioSmsSender REST outbound after handler
    status: pending
  - id: agent-client
    content: IAgentClient + Foundry chat completions implementation
    status: pending
  - id: wire-agent-webhook
    content: Connect Agent + outbound SMS in webhook handler
    status: pending
  - id: tests-foundation
    content: Unit tests for signature + fake Agent; integration tests when SQL available
    status: pending
isProject: false
---

# Chat MVP implementation (Twilio first)

Aligns with [docs/ROADMAP.md](../../docs/ROADMAP.md) phases **1–3**. Prerequisites: docs on branch `cursor/chat-foundation-docs` merged to `develop`.

## Conventions

- Entity naming: **Subscriber** only in code/SQL ([DECISIONS.md](../../docs/DECISIONS.md)).
- Data access: **Dapper** only—no EF.
- Secrets: App Configuration / Key Vault ([ARCHITECTURE.md](../../docs/ARCHITECTURE.md)).

## Phase 1 — SQL + Dapper

- Create `db/scripts/` per [DATA-MODEL.md](../../docs/DATA-MODEL.md).
- Register `IDbConnection` or `ISqlConnectionFactory` in `Program.cs` (or extension).
- Implement repositories under e.g. `api/Data/` or `api/Persistence/`.

## Phase 2 — Twilio

- NuGet: Twilio SDK (or manual HMAC validation per [TWILIO-SMS.md](../../docs/TWILIO-SMS.md)).
- Minimal API route group `/webhooks/twilio`.
- Unknown Subscriber policy: implement decision from [CHAT.md](../../docs/CHAT.md) when product chooses.

## Phase 3 — Agent

- `IAgentClient` per [AGENT-FOUNDRY.md](../../docs/AGENT-FOUNDRY.md).
- Configuration section `Agent:*` in App Configuration.
- Keep webhook handler thin; orchestration service optional if `Program.cs` grows.

## Out of scope for this plan

- Hangfire
- SPA test UI
- EF Core
- Blob payload archive