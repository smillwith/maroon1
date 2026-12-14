# Data model (Azure SQL)

Relational state for **Subscriber** SMS chat: identity lookup at webhook time, **Conversation** threading, and **Message** logging (including Twilio idempotency). Access layer: **[Dapper](https://github.com/DapperLib/Dapper)** over `Microsoft.Data.SqlClient`—**no Entity Framework**.

Product context: [CHAT.md](CHAT.md). Naming ADR: [DECISIONS.md](DECISIONS.md#adr-002-subscriber-naming).

## Schema management

- Versioned **SQL scripts** under `db/scripts/` (numbered, e.g. `000_create_schema_scripts.sql`, `001_create_webhook_request_logs.sql`, `002_create_subscribers.sql`).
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

## Tables (MVP sketch)

### `Conversations`

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK |
| `SubscriberId` | `uniqueidentifier` | FK → `Subscribers.Id` |
| `StartedAt` | `datetime2` | UTC |
| `LastMessageAt` | `datetime2` | Updated on each message |
| External correlation | TBD | Optional Twilio or product ids |

**Threading rule (TBD):** MVP may use “latest open conversation per Subscriber” until explicit rules are documented.

### `Messages`

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | PK |
| `ConversationId` | `uniqueidentifier` | FK → `Conversations.Id` |
| `Direction` | `tinyint` or `nvarchar(10)` | `Inbound` / `Outbound` |
| `Body` | `nvarchar(max)` | SMS text |
| `TwilioMessageSid` | `nvarchar(34)` | **Unique** when present; idempotency for inbound |
| `CreatedAt` | `datetime2` | UTC |
| `AgentRequestId` | `nvarchar(100)` | Optional correlation to Foundry request |

## Indexes

| Index | Purpose |
|-------|---------|
| `UX_Subscribers_PhoneNumber` | Webhook lookup: Twilio `From` → Subscriber |
| `UX_Messages_TwilioMessageSid` | Idempotent inbound handling |
| `IX_Messages_ConversationId_CreatedAt` | Load recent context for Agent |

## C# models and repositories

Mirror table names in domain types. `Subscriber` + `ISubscriberRepository` (`GetByPhoneAsync`, `InsertAsync`) live in [`lib/Maroon1.Persistence`](../lib/Maroon1.Persistence/). Still planned:

- `Conversation`, `Message`
- `MessageDirection` enum: `Inbound`, `Outbound`

| Interface | Responsibilities |
|-----------|------------------|
| `ISubscriberRepository` | Done — lookup by phone, insert (unique phone conflict) |
| `IConversationRepository` | Get or create active conversation for Subscriber |
| `IMessageRepository` | Insert message; `ExistsByTwilioMessageSidAsync`; list recent by conversation for Agent context |

Register `IDbConnection` or a small `ISqlConnectionFactory` with connection string from `ConnectionStrings:Maroon1`.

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