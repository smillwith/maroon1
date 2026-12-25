# Data model (Azure SQL)

Relational state for **Subscriber** SMS chat: identity lookup at webhook time, **Conversation** threading, and **Message** logging (including Twilio idempotency). Access layer: **[Dapper](https://github.com/DapperLib/Dapper)** over `Microsoft.Data.SqlClient`—**no Entity Framework**.

Product context: [CHAT.md](CHAT.md). Naming ADR: [DECISIONS.md](DECISIONS.md#adr-002-subscriber-naming).

## Schema management

- Versioned **SQL scripts** under `db/scripts/` (numbered, e.g. `000_create_schema_scripts.sql` … `006_multi_chat_agents.sql`).
- Scripts are **embedded** in [`lib/Maroon1.Persistence`](../lib/Maroon1.Persistence/) and applied on **Azure Functions** startup when `ConnectionStrings:Maroon1` is set (`AddMaroon1DatabaseMigrations()`). Unique by **file name**; each name runs **once per database** (journal table `SchemaScripts`).
- Do not rename a script after it has been applied; add a new numbered file for further changes.
- Scripts remain idempotent where practical (`IF NOT EXISTS` for objects). Failures fail Functions host startup (fail-fast).
- Minimal API / CI `sqlcmd` apply is still TBD ([DECISIONS.md](DECISIONS.md)).

No `Users` table: the SMS party is always modeled as **Subscriber**.

## Tables (foundation)

### `SchemaScripts`

Journal of applied schema files. Created by [`db/scripts/000_create_schema_scripts.sql`](../db/scripts/000_create_schema_scripts.sql).

| Column | Type | Notes |
|--------|------|--------|
| `Name` | `nvarchar(260)` | PK — script file name (e.g. `001_create_webhook_request_logs.sql`) |
| `AppliedAtUtc` | `datetime2` | UTC; default `SYSUTCDATETIME()` |

### `WebhookRequestLogs`

Raw ingress audit for `POST /api/webhook` on the staging function app (Postman, Twilio, or other callers). Created by [`db/scripts/001_create_webhook_request_logs.sql`](../db/scripts/001_create_webhook_request_logs.sql).

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK |
| `ReceivedAtUtc` | `datetime2` | UTC |
| `HttpMethod` | `nvarchar(10)` | e.g. `POST` |
| `RequestPath` | `nvarchar(500)` | e.g. `/api/webhook` |
| `QueryString` | `nvarchar(2000)` | Optional |
| `ContentType` | `nvarchar(200)` | Optional |
| `Body` | `nvarchar(max)` | Raw body (JSON for Postman tests; form-urlencoded for Twilio) |
| `ClientIp` | `nvarchar(100)` | From `X-Forwarded-For` when present |
| `UserAgent` | `nvarchar(500)` | Optional |
| `HeadersJson` | `nvarchar(max)` | Selected headers (Twilio signature, forwarding, correlation) |
| `CorrelationId` | `uniqueidentifier` | From `X-Correlation-Id` or generated per request |

Indexes: `ReceivedAtUtc` (desc), `CorrelationId`.

### `Subscribers`

Created by [`db/scripts/002_create_subscribers.sql`](../db/scripts/002_create_subscribers.sql). Web login uses phone + password hash ([ADR-004](DECISIONS.md#adr-004-web-subscriber-phonepassword)).

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK, `DEFAULT NEWSEQUENTIALID()` |
| `PhoneNumber` | `nvarchar(20)` | E.164, **unique** |
| `PasswordHash` | `nvarchar(500)` | ASP.NET Identity / PasswordHasher output |
| `DisplayName` | `nvarchar(200)` | Optional |
| `IsActive` | `bit` | Default 1 |
| `CreatedAt` | `datetime2` | UTC |
| `LastChatAgentId` | `nvarchar(50)` | Optional FK → `ChatAgents.Id`; last agent the Subscriber selected (web) |
| `MessageProtectionKey` | `nvarchar(64)` | Optional Base64 AES-256 key for at-rest message obfuscation ([`008_subscriber_message_protection_key.sql`](../db/scripts/008_subscriber_message_protection_key.sql)) |

### `ChatAgents`

Selectable agents for web/SMS routing after selection. Created and seeded by [`db/scripts/006_multi_chat_agents.sql`](../db/scripts/006_multi_chat_agents.sql). Add rows via SQL until an admin API exists; align `FoundryAgentName` with the Foundry portal.

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `nvarchar(50)` | PK — stable slug (e.g. `default`) |
| `DisplayName` | `nvarchar(200)` | UI label |
| `Description` | `nvarchar(2000)` | Short blurb |
| `FoundryAgentName` | `nvarchar(200)` | Foundry agent **name** (not legacy assistant id) |
| `AvatarFileName` | `nvarchar(200)` | PNG file name under SPA `web/public/agents` (default `/agents/…`; see [`007_chat_agent_avatars.sql`](../db/scripts/007_chat_agent_avatars.sql)) |
| `IsActive` | `bit` | Inactive agents are hidden from list APIs |
| `SortOrder` | `int` | List ordering |
| `CreatedAtUtc` | `datetime2` | UTC |

## Accepted transcript vs raw logs

| Store | When written |
|-------|----------------|
| `WebhookRequestLogs` | Every inbound HTTP webhook body (audit) |
| `AgentRequestLogs` | **Every** Foundry/agent attempt, including errors, blocked, and empty replies |
| `Conversations` / `Messages` | **Only** valid accepted Subscriber text and accepted Agent replies. Lazy: a `Conversations` row is created on the **first accepted `Messages` insert**. |

Blocked or error agent output never becomes a `Messages` row. An accepted inbound message may create the conversation even if the later agent call fails (that failure stays on `AgentRequestLogs`; `ConversationId` on the log may be null if nothing was accepted yet).

MVP threading: **one conversation per Subscriber per chat agent** (`UX_Conversations_SubscriberId_ChatAgentId`).

## Tables (chat)

### `Conversations`

Created by [`db/scripts/003_create_conversations.sql`](../db/scripts/003_create_conversations.sql).

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK, `DEFAULT NEWSEQUENTIALID()` |
| `SubscriberId` | `uniqueidentifier` | FK → `Subscribers.Id` |
| `ChatAgentId` | `nvarchar(50)` | FK → `ChatAgents.Id` |
| `StartedAt` | `datetime2` | UTC |
| `LastMessageAt` | `datetime2` | Updated on each accepted message |
| `FoundryConversationId` | `nvarchar(100)` | Set on accepted outbound agent turns |
| `FoundryLastResponseId` | `nvarchar(100)` | Set on accepted outbound agent turns |

### `Messages`

Created by [`db/scripts/004_create_messages.sql`](../db/scripts/004_create_messages.sql). Accepted transcript only.

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK |
| `ConversationId` | `uniqueidentifier` | FK → `Conversations.Id` |
| `Direction` | `nvarchar(10)` | `Inbound` / `Outbound` |
| `Channel` | `nvarchar(10)` | `Sms` / `Web` |
| `Body` | `nvarchar(max)` | Accepted text; may be `mrn1:v1:` AES-GCM ciphertext when the Subscriber has a protection key |
| `TwilioMessageSid` | `nvarchar(34)` | Unique when present (filtered unique index) |
| `AgentRequestLogId` | `uniqueidentifier` | Optional FK → `AgentRequestLogs` for outbound |
| `CreatedAt` | `datetime2` | UTC |

### `AgentRequestLogs`

Created by [`db/scripts/005_create_agent_request_logs.sql`](../db/scripts/005_create_agent_request_logs.sql). No FK to `Conversations` so a log can exist before a lazy conversation row.

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK |
| `SubscriberId` | `uniqueidentifier` | Optional FK → `Subscribers` |
| `ChatAgentId` | `nvarchar(50)` | Optional FK → `ChatAgents` |
| `ConversationId` | `uniqueidentifier` | Optional, **no FK** |
| `Channel` | `nvarchar(10)` | `Sms` / `Web` / `Test` |
| `CorrelationId` | `uniqueidentifier` | Align with webhook correlation |
| `Status` | `nvarchar(40)` | `Pending`, `Accepted`, `Error`, `Blocked`, `Empty` |
| `RequestBody` | `nvarchar(max)` | Prompt / question |
| `ResponseBody` | `nvarchar(max)` | Raw Foundry text or error payload |
| `FoundryConversationId` | `nvarchar(100)` | Optional |
| `FoundryResponseId` | `nvarchar(100)` | Optional |
| `Error` | `nvarchar(2000)` | Exception or blocked reason |
| `CreatedAt` | `datetime2` | UTC |
| `CompletedAt` | `datetime2` | Null while `Pending` |

## Indexes

| Index | Purpose |
|-------|---------|
| `UX_Subscribers_PhoneNumber` | Webhook lookup: Twilio `From` → Subscriber |
| `UX_Conversations_SubscriberId_ChatAgentId` | One conversation thread per Subscriber per chat agent |
| `IX_AgentRequestLogs_SubscriberId_ChatAgentId_CreatedAt` | Filter agent attempts by agent |
| `UX_Messages_TwilioMessageSid` | Idempotent inbound SMS |
| `IX_Messages_ConversationId_CreatedAt` | Load recent context (default take 20) |

## C# models and repositories

Mirror table names in [`lib/Maroon1.Persistence`](../lib/Maroon1.Persistence/). Shared orchestration is `IChatStore` (`LogAgentAttemptAsync`, `CompleteAgentAttemptAsync` does **not** write `Messages`, `TryAppendAcceptedMessageAsync`, `ListRecentMessagesAsync` take 20 oldest-first).

| Interface | Responsibilities |
|-----------|------------------|
| `ISubscriberRepository` | Lookup by phone / id, insert, update `LastChatAgentId` |
| `IChatAgentRepository` | List active agents, get by id |
| `IConversationRepository` | Get by Subscriber + `ChatAgentId` / id, insert, update activity + Foundry ids |
| `IMessageRepository` | Insert; get/exists by Twilio SID; list recent by conversation |
| `IAgentRequestLogRepository` | Insert attempt; complete with raw response/error |
| `IChatStore` | Lazy conversation + accepted messages; always log agent attempts |

Register via `AddMaroon1Persistence()` (`ISqlConnectionFactory` + repositories + `IChatStore`).

## Example query patterns (illustrative)

Subscriber lookup (parameterized):

```sql
SELECT Id, PhoneNumber, DisplayName, IsActive, CreatedAt
FROM Subscribers
WHERE PhoneNumber = @PhoneNumber;
```

Recent messages for Agent context:

```sql
SELECT TOP (@Take) Id, Direction, Body, CreatedAt
FROM Messages
WHERE ConversationId = @ConversationId
ORDER BY CreatedAt DESC;
```

## Health and readiness

When `ConnectionStrings:Maroon1` is configured, staging plans include `GET /ready` with SQL connectivity (see staging deploy plan in `.cursor/plans/`). Chat schema does not change that pattern.