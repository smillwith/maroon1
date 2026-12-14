-- Accepted transcript only (Inbound Subscriber / Outbound Agent).
-- Blocked or error agent output is stored in AgentRequestLogs, not here.

IF OBJECT_ID(N'dbo.Messages', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Messages
    (
        Id                  uniqueidentifier NOT NULL
            CONSTRAINT PK_Messages PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        ConversationId      uniqueidentifier NOT NULL
            CONSTRAINT FK_Messages_Conversations REFERENCES dbo.Conversations (Id),
        Direction           nvarchar(10)     NOT NULL,
        Channel             nvarchar(10)     NOT NULL,
        Body                nvarchar(max)    NOT NULL,
        TwilioMessageSid    nvarchar(34)     NULL,
        AgentRequestLogId   uniqueidentifier NULL,
        CreatedAt           datetime2(7)     NOT NULL
            CONSTRAINT DF_Messages_CreatedAt DEFAULT (SYSUTCDATETIME())
    );

    CREATE UNIQUE INDEX UX_Messages_TwilioMessageSid
        ON dbo.Messages (TwilioMessageSid)
        WHERE TwilioMessageSid IS NOT NULL;

    CREATE INDEX IX_Messages_ConversationId_CreatedAt
        ON dbo.Messages (ConversationId, CreatedAt);
END
GO
