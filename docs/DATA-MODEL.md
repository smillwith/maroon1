# Data model (Azure SQL)

Relational state for **Subscriber** SMS chat: identity lookup at webhook time, **Conversation** threading, and **Message** logging (including Twilio idempotency). Access layer: **[Dapper](https://github.com/DapperLib/Dapper)** over `Microsoft.Data.SqlClient`—**no Entity Framework**.

Product context: [CHAT.md](CHAT.md). Naming ADR: [DECISIONS.md](DECISIONS.md#adr-002-subscriber-naming).

## Schema management

- Versioned **SQL scripts** under `db/scripts/` (numbered, e.g. `000_create_schema_scripts.sql` … `006_create_chat_work_items.sql`).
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

## Accepted transcript vs raw logs

| Store | When written |
|-------|----------------|
| `WebhookRequestLogs` | Every inbound HTTP webhook body (audit) |
| `AgentRequestLogs` | **Every** Foundry/agent attempt, including errors, blocked, and empty replies |
| `Conversations` / `Messages` | **Only** valid accepted Subscriber text and accepted Agent replies. Lazy: a `Conversations` row is created on the **first accepted `Messages` insert**. |

Blocked or error agent output never becomes a `Messages` row. An accepted inbound message may create the conversation even if the later agent call fails (that failure stays on `AgentRequestLogs`; `ConversationId` on the log may be null if nothing was accepted yet).

MVP threading: **one conversation per Subscriber** (`UX_Conversations_SubscriberId`).

## Tables (chat)

### `Conversations`

Created by [`db/scripts/003_create_conversations.sql`](../db/scripts/003_create_conversations.sql).

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK, `DEFAULT NEWSEQUENTIALID()` |
| `SubscriberId` | `uniqueidentifier` | FK → `Subscribers.Id`, **unique** |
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
| `Body` | `nvarchar(max)` | Accepted text |
| `TwilioMessageSid` | `nvarchar(34)` | Unique when present (filtered unique index) |
| `AgentRequestLogId` | `uniqueidentifier` | Optional FK → `AgentRequestLogs` for outbound |
| `CreatedAt` | `datetime2` | UTC |

### `AgentRequestLogs`

Created by [`db/scripts/005_create_agent_request_logs.sql`](../db/scripts/005_create_agent_request_logs.sql). No FK to `Conversations` so a log can exist before a lazy conversation row.

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK |
| `SubscriberId` | `uniqueidentifier` | Optional FK → `Subscribers` |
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

### `ChatWorkItems`

Created by [`db/scripts/006_create_chat_work_items.sql`](../db/scripts/006_create_chat_work_items.sql). Web Send enqueues here; `ChatProcessWork` (timer, every 5 minutes) claims a row and runs the agent turn. SMS inbound does **not** use this table.

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK |
| `SubscriberId` | `uniqueidentifier` | FK → `Subscribers` |
| `InboundMessageId` | `uniqueidentifier` | FK → `Messages` (accepted web inbound) |
| `Channel` | `nvarchar(10)` | `Web` |
| `Body` | `nvarchar(max)` | Subscriber text for the worker |
| `CorrelationId` | `uniqueidentifier` | Align with HTTP correlation |
| `Status` | `nvarchar(20)` | `Queued`, `Processing`, `Completed`, `Failed` |
| `AttemptCount` | `int` | Incremented on each claim |
| `LockedAtUtc` | `datetime2` | Set while `Processing` |
| `LeaseExpiresAtUtc` | `datetime2` | Stuck `Processing` rows are reclaimable after 10 minutes |
| `AgentRequestLogId` | `uniqueidentifier` | Optional |
| `LastError` | `nvarchar(2000)` | Exception message on `Failed` |
| `CreatedAtUtc` | `datetime2` | UTC |
| `CompletedAtUtc` | `datetime2` | Set on `Completed` / `Failed` |

Stored procedures: `ChatWorkItems_Enqueue`, `ChatWorkItems_Dequeue` (`UPDLOCK, READPAST, ROWLOCK`), `ChatWorkItems_Complete`, `ChatWorkItems_Fail`, `ChatWorkItems_ListPendingBySubscriber` (`Queued` and `Processing` only).

## Indexes

| Index | Purpose |
|-------|---------|
| `UX_Subscribers_PhoneNumber` | Webhook lookup: Twilio `From` → Subscriber |
| `UX_Conversations_SubscriberId` | One active conversation per Subscriber |
| `UX_Messages_TwilioMessageSid` | Idempotent inbound SMS |
| `IX_Messages_ConversationId_CreatedAt` | Load recent context (default take 20) |
| `IX_ChatWorkItems_Status_CreatedAtUtc` | Timer dequeue FIFO |
| `IX_ChatWorkItems_SubscriberId_Status` | Pending list for GET `/api/chat/messages` |

## C# models and repositories

Mirror table names in [`lib/Maroon1.Persistence`](../lib/Maroon1.Persistence/). Shared orchestration is `IChatStore` (`LogAgentAttemptAsync`, `CompleteAgentAttemptAsync` does **not** write `Messages`, `TryAppendAcceptedMessageAsync`, `ListRecentMessagesAsync` take 20 oldest-first).

| Interface | Responsibilities |
|-----------|------------------|
| `ISubscriberRepository` | Lookup by phone, insert (unique phone conflict) |
| `IConversationRepository` | Get by Subscriber / id, insert, update activity + Foundry ids |
| `IMessageRepository` | Insert; get/exists by Twilio SID; list recent by conversation |
| `IAgentRequestLogRepository` | Insert attempt; complete with raw response/error |
| `IChatWorkItemRepository` | Enqueue / dequeue / complete / fail / list pending |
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