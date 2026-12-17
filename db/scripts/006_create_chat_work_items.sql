-- Web chat work queue. HTTP enqueues; the timer worker claims rows and calls Foundry.

IF OBJECT_ID(N'dbo.ChatWorkItems', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ChatWorkItems
    (
        Id                  uniqueidentifier NOT NULL
            CONSTRAINT PK_ChatWorkItems PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        SubscriberId        uniqueidentifier NOT NULL
            CONSTRAINT FK_ChatWorkItems_Subscribers REFERENCES dbo.Subscribers (Id),
        InboundMessageId    uniqueidentifier NOT NULL
            CONSTRAINT FK_ChatWorkItems_Messages REFERENCES dbo.Messages (Id),
        Channel             nvarchar(10)     NOT NULL,
        Body                nvarchar(max)    NOT NULL,
        CorrelationId       uniqueidentifier NOT NULL,
        Status              nvarchar(20)     NOT NULL,
        AttemptCount        int              NOT NULL
            CONSTRAINT DF_ChatWorkItems_AttemptCount DEFAULT (0),
        LockedAtUtc         datetime2(7)     NULL,
        LeaseExpiresAtUtc   datetime2(7)     NULL,
        AgentRequestLogId   uniqueidentifier NULL,
        LastError           nvarchar(2000)   NULL,
        CreatedAtUtc        datetime2(7)     NOT NULL
            CONSTRAINT DF_ChatWorkItems_CreatedAtUtc DEFAULT (SYSUTCDATETIME()),
        CompletedAtUtc      datetime2(7)     NULL
    );

    CREATE INDEX IX_ChatWorkItems_Status_CreatedAtUtc
        ON dbo.ChatWorkItems (Status, CreatedAtUtc);

    CREATE INDEX IX_ChatWorkItems_SubscriberId_Status
        ON dbo.ChatWorkItems (SubscriberId, Status);
END
GO

CREATE OR ALTER PROCEDURE dbo.ChatWorkItems_Enqueue
    @SubscriberId uniqueidentifier,
    @InboundMessageId uniqueidentifier,
    @Channel nvarchar(10),
    @Body nvarchar(max),
    @CorrelationId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;

    INSERT INTO dbo.ChatWorkItems (
        SubscriberId,
        InboundMessageId,
        Channel,
        Body,
        CorrelationId,
        Status)
    OUTPUT
        INSERTED.Id,
        INSERTED.SubscriberId,
        INSERTED.InboundMessageId,
        INSERTED.Channel,
        INSERTED.Body,
        INSERTED.CorrelationId,
        INSERTED.Status,
        INSERTED.AttemptCount,
        INSERTED.LockedAtUtc,
        INSERTED.LeaseExpiresAtUtc,
        INSERTED.AgentRequestLogId,
        INSERTED.LastError,
        INSERTED.CreatedAtUtc,
        INSERTED.CompletedAtUtc
    VALUES (
        @SubscriberId,
        @InboundMessageId,
        @Channel,
        @Body,
        @CorrelationId,
        N'Queued');
END
GO

CREATE OR ALTER PROCEDURE dbo.ChatWorkItems_Dequeue
    @LeaseSeconds int = 600
AS
BEGIN
    SET NOCOUNT ON;

    DECLARE @now datetime2(7) = SYSUTCDATETIME();

    WITH claim AS (
        SELECT TOP (1) *
        FROM dbo.ChatWorkItems WITH (UPDLOCK, READPAST, ROWLOCK)
        WHERE Status = N'Queued'
           OR (Status = N'Processing' AND LeaseExpiresAtUtc IS NOT NULL AND LeaseExpiresAtUtc < @now)
        ORDER BY CreatedAtUtc ASC
    )
    UPDATE claim
    SET Status = N'Processing',
        AttemptCount = AttemptCount + 1,
        LockedAtUtc = @now,
        LeaseExpiresAtUtc = DATEADD(second, @LeaseSeconds, @now)
    OUTPUT
        INSERTED.Id,
        INSERTED.SubscriberId,
        INSERTED.InboundMessageId,
        INSERTED.Channel,
        INSERTED.Body,
        INSERTED.CorrelationId,
        INSERTED.Status,
        INSERTED.AttemptCount,
        INSERTED.LockedAtUtc,
        INSERTED.LeaseExpiresAtUtc,
        INSERTED.AgentRequestLogId,
        INSERTED.LastError,
        INSERTED.CreatedAtUtc,
        INSERTED.CompletedAtUtc;
END
GO

CREATE OR ALTER PROCEDURE dbo.ChatWorkItems_Complete
    @Id uniqueidentifier,
    @AgentRequestLogId uniqueidentifier = NULL
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.ChatWorkItems
    SET Status = N'Completed',
        AgentRequestLogId = COALESCE(@AgentRequestLogId, AgentRequestLogId),
        LastError = NULL,
        LeaseExpiresAtUtc = NULL,
        CompletedAtUtc = SYSUTCDATETIME()
    WHERE Id = @Id;
END
GO

CREATE OR ALTER PROCEDURE dbo.ChatWorkItems_Fail
    @Id uniqueidentifier,
    @LastError nvarchar(2000) = NULL,
    @AgentRequestLogId uniqueidentifier = NULL
AS
BEGIN
    SET NOCOUNT ON;

    UPDATE dbo.ChatWorkItems
    SET Status = N'Failed',
        LastError = @LastError,
        AgentRequestLogId = COALESCE(@AgentRequestLogId, AgentRequestLogId),
        LeaseExpiresAtUtc = NULL,
        CompletedAtUtc = SYSUTCDATETIME()
    WHERE Id = @Id;
END
GO

CREATE OR ALTER PROCEDURE dbo.ChatWorkItems_ListPendingBySubscriber
    @SubscriberId uniqueidentifier
AS
BEGIN
    SET NOCOUNT ON;

    SELECT
        Id,
        SubscriberId,
        InboundMessageId,
        Channel,
        Body,
        CorrelationId,
        Status,
        AttemptCount,
        LockedAtUtc,
        LeaseExpiresAtUtc,
        AgentRequestLogId,
        LastError,
        CreatedAtUtc,
        CompletedAtUtc
    FROM dbo.ChatWorkItems
    WHERE SubscriberId = @SubscriberId
      AND Status IN (N'Queued', N'Processing')
    ORDER BY CreatedAtUtc ASC;
END
GO
