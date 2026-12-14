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