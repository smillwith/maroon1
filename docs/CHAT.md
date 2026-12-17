# SMS chat product

**maroon1** will provide two-way **SMS chat** between a **Subscriber** and an in-app **Agent** backed by **Azure AI Foundry** chat completions. The API is the trusted edge for Twilio webhooks and outbound SMS; it persists conversation state in **Azure SQL** via [Dapper](https://github.com/DapperLib/Dapper).

For platform context see [OVERVIEW.md](OVERVIEW.md) and [ARCHITECTURE.md](ARCHITECTURE.md). For delivery order see [ROADMAP.md](ROADMAP.md).

## Naming

| Term | Usage |
|------|--------|
| **Subscriber** | **Canonical** name in C# types, SQL tables/columns, repositories, and APIs (e.g. `Subscriber`, `Subscribers`, `SubscriberId`). |
| **User** | Allowed in narrative docs, stakeholder copy, and comments when it reads more naturally. **User means Subscriber** unless a future, distinct identity type is introduced. |
| **Agent** | Application service that calls Foundry chat completions—not a deployed Foundry “agent” in the MVP. See [AGENT-FOUNDRY.md](AGENT-FOUNDRY.md). |

**Rule:** Do not introduce a `Users` table or `User` entity for the SMS party without an explicit architecture decision.

## Glossary

| Term | Meaning |
|------|---------|
| **Subscriber** | Person (or account) identified primarily by **E.164 phone number** for SMS. |
| **Conversation** | Thread of messages tied to one Subscriber; used to load context for the Agent. |
| **Message** | One inbound (from Twilio) or outbound (to Twilio) SMS body and metadata. |
| **Agent** | Code path that builds a chat request from recent Messages and returns assistant text. |

## Happy-path flow

```mermaid
sequenceDiagram
  participant Sub as Subscriber
  participant Twilio as Twilio
  participant API as maroon1_Functions
  participant SQL as Azure_SQL
  participant Agent as Foundry_Chat

  Sub->>Twilio: SMS inbound
  Twilio->>API: POST webhook
  API->>API: Validate signature
  API->>SQL: Resolve Subscriber by From
  API->>SQL: Log inbound Message
  API->>Agent: Chat completion request
  Agent-->>API: Assistant text
  API->>SQL: Log outbound Message
  API->>Twilio: REST send SMS
  Twilio->>Sub: SMS reply
  API-->>Twilio: 200 empty or TwiML
```

**Web chat** is fire-and-forget: `POST /api/chat/messages` stores the Subscriber message and a `ChatWorkItems` row, then returns. The SPA shows the message as sent and polls `GET /api/chat/messages` every 60 seconds. Timer `ChatProcessWork` (every 5 minutes) claims queue rows, calls Foundry, and writes the accepted outbound `Messages` row. Cold start after idle is expected.

Details: [TWILIO-SMS.md](TWILIO-SMS.md), [AGENT-FOUNDRY.md](AGENT-FOUNDRY.md), [DATA-MODEL.md](DATA-MODEL.md).

## Configuration keys (names only)

Store values in **Azure App Configuration** / Key Vault in deployed environments; use user secrets or env vars locally. **Never commit secrets.**

| Key area | Example keys |
|----------|----------------|
| SQL | `ConnectionStrings:Maroon1` |
| Twilio | `Twilio:AccountSid`, `Twilio:AuthToken`, `Twilio:MessagingServiceSid` or `Twilio:FromNumber`, `Twilio:WebhookAuthToken` (if distinct) |
| Foundry / Azure OpenAI | TBD — e.g. endpoint, deployment/model name, API key reference (see [AGENT-FOUNDRY.md](AGENT-FOUNDRY.md)) |
| App Configuration | `AzureAppConfiguration:Endpoint` |
| Web auth | `Auth:JwtSigningKey`, `Auth:JwtIssuer`, `Auth:JwtAudience` |

## Open questions (TBD)

| Topic | Notes |
|-------|--------|
| **Subscriber authentication** | Web: E.164 phone + password ([ADR-004](DECISIONS.md#adr-004-web-subscriber-phonepassword)). SMS PIN / allow-list still TBD. |
| **Conversation threading** | MVP: one active conversation per Subscriber. |
| **Unknown phone numbers** | MVP: enroll SMS, no `Conversations` row (Subscriber must register on the web). |

## MVP non-goals

- **Hangfire** or other background job hosts (documented for later).
- Deployed **Foundry agents** with tools and multi-step orchestration.
- Voice, MMS, or channels beyond SMS and the web Chat UI.

## Related documents

| Document | Contents |
|----------|----------|
| [DATA-MODEL.md](DATA-MODEL.md) | Tables, indexes, Dapper repositories |
| [TWILIO-SMS.md](TWILIO-SMS.md) | Webhook route, signature, idempotency |
| [AGENT-FOUNDRY.md](AGENT-FOUNDRY.md) | Chat client, context window, errors |
| [DECISIONS.md](DECISIONS.md) | ADRs (Twilio-first, Subscriber, Dapper) |
| [ROADMAP.md](ROADMAP.md) | Phased implementation |