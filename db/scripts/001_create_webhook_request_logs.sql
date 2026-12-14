-- Raw inbound webhook audit log (function POST /api/webhook).
-- Apply against the Maroon1 database before enabling SQL persistence in staging.

IF OBJECT_ID(N'dbo.WebhookRequestLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.WebhookRequestLogs
    (
        Id              uniqueidentifier NOT NULL
            CONSTRAINT PK_WebhookRequestLogs PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        ReceivedAtUtc   datetime2(7)     NOT NULL,
        HttpMethod      nvarchar(10)     NOT NULL,
        RequestPath     nvarchar(500)    NOT NULL,
        QueryString     nvarchar(2000)   NULL,
        ContentType     nvarchar(200)    NULL,
        Body            nvarchar(max)    NULL,
        ClientIp        nvarchar(100)    NULL,
        UserAgent       nvarchar(500)    NULL,
        HeadersJson     nvarchar(max)    NULL,
        CorrelationId   uniqueidentifier NOT NULL
    );

    CREATE INDEX IX_WebhookRequestLogs_ReceivedAtUtc
        ON dbo.WebhookRequestLogs (ReceivedAtUtc DESC);

    CREATE INDEX IX_WebhookRequestLogs_CorrelationId
        ON dbo.WebhookRequestLogs (CorrelationId);
END
GO