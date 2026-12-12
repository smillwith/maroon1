-- maroon1 foundation schema: subscriptions + incoming SMS audit log
-- Idempotent where practical. Target: Azure SQL / SQL Server.

IF OBJECT_ID(N'dbo.Subscriptions', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Subscriptions
    (
        Id              UNIQUEIDENTIFIER NOT NULL CONSTRAINT PK_Subscriptions PRIMARY KEY,
        MobileNumber    NVARCHAR(20)     NOT NULL,
        Status          TINYINT          NOT NULL,
        CreatedAtUtc    DATETIME2        NOT NULL CONSTRAINT DF_Subscriptions_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        UpdatedAtUtc    DATETIME2        NOT NULL CONSTRAINT DF_Subscriptions_UpdatedAtUtc DEFAULT (SYSUTCDATETIME())
    );

    CREATE UNIQUE INDEX UX_Subscriptions_MobileNumber ON dbo.Subscriptions (MobileNumber);
END;
GO

IF OBJECT_ID(N'dbo.IncomingSmsLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.IncomingSmsLogs
    (
        Id              BIGINT IDENTITY(1, 1) NOT NULL CONSTRAINT PK_IncomingSmsLogs PRIMARY KEY,
        MessageSid      NVARCHAR(34)          NOT NULL,
        AccountSid      NVARCHAR(34)          NULL,
        [From]          NVARCHAR(20)          NULL,
        [To]            NVARCHAR(20)          NULL,
        Body            NVARCHAR(MAX)         NULL,
        NumMedia        INT                   NULL,
        RawFormJson     NVARCHAR(MAX)         NOT NULL,
        ReceivedAtUtc   DATETIME2             NOT NULL CONSTRAINT DF_IncomingSmsLogs_ReceivedAtUtc DEFAULT (SYSUTCDATETIME())
    );

    CREATE INDEX IX_IncomingSmsLogs_MessageSid ON dbo.IncomingSmsLogs (MessageSid);
    CREATE INDEX IX_IncomingSmsLogs_ReceivedAtUtc ON dbo.IncomingSmsLogs (ReceivedAtUtc DESC);
END;
GO

-- SubscriptionStatus in application code: 0 = Inactive, 1 = Active, 2 = Cancelled