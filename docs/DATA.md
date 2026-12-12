# Data layer

maroon1 uses **Azure SQL** for durable relational state. Data access is **Dapper** with per-entity `*Store` classes that inherit from a shared [`DataStore`](../api/Data/DataStore.cs) base type.

## Connection string

| Key | Usage |
|-----|--------|
| `ConnectionStrings:Maroon1` | Primary database connection (Azure SQL in deployed environments) |

In Azure, store the connection string in Key Vault and surface it through App Configuration (for example Key Vault secret `SqlConnectionString` mapped to `ConnectionStrings:Maroon1`). Locally, use environment variables or .NET User Secrets—never commit credentials.

When the connection string is **empty**, the API still serves `GET /health`. SQL-backed stores throw when invoked without a connection string. `GET /ready` is registered only when the connection string is configured.

## Schema migrations

Versioned SQL scripts live under [`db/migrations/`](../db/migrations/). Apply them manually (or via your deployment pipeline) against the target database before enabling features that depend on those tables.

```bash
# Example: sqlcmd against Azure SQL (adjust server, database, auth)
sqlcmd -S sql-maroon1-staging.database.windows.net -d maroon1 -G -i db/migrations/001_subscriptions_and_incoming_sms.sql
```

Optional dev seed data: [`db/seed/dev_subscriptions.sql`](../db/seed/dev_subscriptions.sql) (not executed by the application).

## Tables (foundation)

### `dbo.Subscriptions`

Represents an end-user **subscriber** entitled to use the service. The subscription key is **mobile number** (E.164, e.g. `+15551234567`). Only **Active** subscriptions will gate inbound processing in a future round; the schema exists now for account management.

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `uniqueidentifier` | Primary key |
| `MobileNumber` | `nvarchar(20)` | Unique |
| `Status` | `tinyint` | See `SubscriptionStatus` in code |
| `CreatedAtUtc`, `UpdatedAtUtc` | `datetime2` | Audit |

### `dbo.IncomingSmsLogs`

Audit log of inbound Twilio SMS webhooks.

| Column | Type | Notes |
|--------|------|--------|
| `Id` | `bigint` | Identity primary key |
| `MessageSid` | `nvarchar(34)` | Twilio message SID (indexed; unique deferred) |
| `AccountSid`, `From`, `To`, `Body` | | Normalized fields |
| `NumMedia` | `int` | Nullable |
| `RawFormJson` | `nvarchar(max)` | Full form payload snapshot |
| `ReceivedAtUtc` | `datetime2` | Server receipt time |

## Store classes

| Store | Entity | Responsibilities (foundation) |
|-------|--------|-------------------------------|
| [`SubscriptionStore`](../api/Stores/SubscriptionStore.cs) | `Subscription` | `GetByMobileNumberAsync`, `InsertAsync` |
| [`IncomingSmsLogStore`](../api/Stores/IncomingSmsLogStore.cs) (`IIncomingSmsLogStore`) | `IncomingSmsLog` | `InsertAsync` |

Add new entities by creating a migration script, a model under `api/Models/`, and a store under `api/Stores/`.

## Local database options

- **Azure SQL** (dev/staging server) with firewall rules for your client IP.
- **SQL Server in Docker** for isolated local work:

  ```bash
  docker run -e "ACCEPT_EULA=Y" -e "MSSQL_SA_PASSWORD=Your_password123" -p 1433:1433 -d mcr.microsoft.com/mssql/server:2022-latest
  ```

  Connection string example: `Server=localhost,1433;Database=maroon1;User Id=sa;Password=Your_password123;TrustServerCertificate=True`

Apply [`db/migrations/001_subscriptions_and_incoming_sms.sql`](../db/migrations/001_subscriptions_and_incoming_sms.sql) after creating the `maroon1` database.