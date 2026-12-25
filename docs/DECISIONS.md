# Architecture decisions (ADR log)

Lightweight records for **maroon1** chat work. Status: **Accepted** unless noted.

---

## ADR-001: Twilio-first MVP slice

**Status:** Accepted  
**Date:** 2025-12-12

### Context

We need a first vertical slice for Subscriber chat. Options included a SPA/HTTP test harness vs. real Twilio SMS webhooks.

### Decision

Implement **Twilio SMS + webhooks** before any SPA test UI. The API, SQL logging, and Agent client are validated with real inbound SMS.

### Consequences

- Local dev depends on a public HTTPS tunnel (e.g. ngrok) and Twilio console configuration.
- Faster validation of signature validation, idempotency, and E.164 Subscriber lookup.
- SPA harness deferred to [ROADMAP.md](ROADMAP.md) “Later”.

---

## ADR-002: Subscriber naming

**Status:** Accepted  
**Date:** 2025-12-12

### Context

Stakeholders may say “User”; the domain entity is the SMS party.

### Decision

- **Subscriber** is canonical in **C#**, **SQL** (`Subscribers`, `SubscriberId`), and HTTP/domain APIs.
- **User** may appear in prose and comments as an alias meaning Subscriber.
- Do not add a `Users` table for this concept without a new ADR.

### Consequences

- Consistent grep and schema naming.
- Docs must state the User alias rule once ([CHAT.md](CHAT.md)).

---

## ADR-003: Dapper for SQL access

**Status:** Accepted  
**Date:** 2025-12-12

### Context

Azure SQL will back Subscribers and Messages. ORM vs. micro-ORM choice affects migrations and query style.

### Decision

Use **[Dapper](https://github.com/DapperLib/Dapper)** with **ADO.NET** (`Microsoft.Data.SqlClient`). **Do not use Entity Framework.**

Schema evolution uses **versioned SQL scripts** (see [DATA-MODEL.md](DATA-MODEL.md)).

### Consequences

- Explicit SQL in scripts and repositories; no EF migrations.
- **Staging Functions:** pending files in `db/scripts/` are applied at worker startup (embedded in Persistence, journaled in `dbo.SchemaScripts` by name). Host startup fails if a new script errors.
- **Open:** Minimal API / container startup and a dedicated CI/CD `sqlcmd` step—still optional; not required for the Functions path.

---

## ADR-004: Web Subscriber phone+password

**Status:** Accepted  
**Date:** 2026-12-13

### Context

The `web/` SPA needs Register and Login. SMS identity is **Subscriber** (phone). Email and a `Users` table were rejected.

### Decision

- Web accounts **are Subscribers**. Required **E.164 phone** + **password hash** on `dbo.Subscribers`.
- Functions expose `POST /api/auth/register` and `POST /api/auth/login` and return a short-lived **HMAC JWT**.
- The SPA consumes OpenAPI from the function app (`GET /api/swagger.json`) via Hey API + TanStack Query.

### Consequences

- Phone is the login identifier (same as SMS `From`).
- JWT signing key lives in App Configuration (`Auth:JwtSigningKey`).
- Password reset, lockout, and refresh tokens are later work.

---

## ADR-005: Subscriber message obfuscation (first pass)

**Status:** Accepted  
**Date:** 2026-12-24

### Context

Chat transcripts and agent attempt logs in SQL are readable to anyone with database access. We want a lightweight deterrent, not compliance-grade encryption.

### Decision

- Per-Subscriber random **AES-256-GCM** key, generated at register/login, stored on `Subscribers.MessageProtectionKey` and returned to the web client for **localStorage** (client decrypts `GET /api/chat/messages` bodies).
- **`Messages.Body`** and **`AgentRequestLogs`** request/response text are protected at the persistence layer when a key exists; prefix `mrn1:v1:` marks ciphertext. Legacy plaintext rows are unchanged.
- Functions decrypt server-side for Foundry and SMS outbound. Not a substitute for TLS or Key Vault–backed secrets.

### Consequences

- DB dumps show obfuscated chat text; keys in SQL are reversible by design for this phase.
- Web must retain the protection key (login/register response or `GET /api/auth/message-key`).

---

## ADR-006: Async web chat queue infrastructure

**Status:** Accepted  
**Date:** 2026-12-24

### Context

Web chat enqueues agent turns on the function app **AzureWebJobsStorage** account. That account may differ from the catalog `storageAccount` in inventory (e.g. Flex Consumption **rgmaroon1staging8ec5** vs **stmaroon1staging**). RBAC and app settings are required for enqueue and `QueueTrigger`.

### Decision

- Discover records a **jobs storage** resource from live function app settings (`AzureWebJobsStorage__queueServiceUri`).
- **`infra/staging/run.ps1 -Phase roles`** assigns queue roles on jobs storage for both enqueue and Flex **scale-from-zero** on `QueueTrigger`: **Storage Queue Data Contributor**, **Storage Queue Data Reader**, **Storage Queue Data Message Processor**, plus **Storage Blob Data Contributor**. Roles must target the same principal as **`AzureWebJobsStorage__clientId`** (user-assigned when that setting is set—not the system-assigned principal). Also sets `Chat__AgentTurnQueueName` and `AZURE_CLIENT_ID`.
- **`deploy-function-staging.yml`** runs the roles phase after each function deploy (same OIDC principal; needs permission to assign roles).

### Consequences

- New Azure chat features that depend on platform resources must extend `RoleSpecs` / discover, not only application code.
- GitHub Actions deploy identity must be able to create role assignments on the jobs storage scope.
- Canonical identity/RBAC table: [FLEX-JOBS-IDENTITY.md](FLEX-JOBS-IDENTITY.md).

---

## Deferred: Hangfire

**Status:** Proposed / deferred

Background work (retries, scheduled sends, reconciliation) may use **Hangfire** later. No package or hosting decision until requirements exist. See [ROADMAP.md](ROADMAP.md).

---

## Open items (not yet ADRs)

| Topic | Notes |
|-------|--------|
| Subscriber authentication | Web: phone+password JWT (ADR-004); SMS PIN/allow-list still TBD |
| Conversation threading | Single active thread vs. multiple |
| Foundry endpoint and model | Keys and deployment id |
| Unknown `From` on webhook | Reject vs. enroll |
| SQL script deployment | Manual vs. automated in staging |