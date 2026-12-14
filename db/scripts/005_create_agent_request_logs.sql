-- Raw Foundry/agent attempts, including errors and blocked/empty responses.
-- No FK to Conversations: a log can exist before a lazy conversation row.

IF OBJECT_ID(N'dbo.AgentRequestLogs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.AgentRequestLogs
    (
        Id                      uniqueidentifier NOT NULL
            CONSTRAINT PK_AgentRequestLogs PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        SubscriberId            uniqueidentifier NULL
            CONSTRAINT FK_AgentRequestLogs_Subscribers REFERENCES dbo.Subscribers (Id),
        ConversationId          uniqueidentifier NULL,
        Channel                 nvarchar(10)     NOT NULL,
        CorrelationId           uniqueidentifier NOT NULL,
        Status                  nvarchar(40)     NOT NULL,
        RequestBody             nvarchar(max)    NULL,
        ResponseBody            nvarchar(max)    NULL,
        FoundryConversationId   nvarchar(100)    NULL,
        FoundryResponseId       nvarchar(100)    NULL,
        Error                   nvarchar(2000)   NULL,
        CreatedAt               datetime2(7)     NOT NULL
            CONSTRAINT DF_AgentRequestLogs_CreatedAt DEFAULT (SYSUTCDATETIME()),
        CompletedAt             datetime2(7)     NULL
    );

    CREATE INDEX IX_AgentRequestLogs_SubscriberId_CreatedAt
        ON dbo.AgentRequestLogs (SubscriberId, CreatedAt DESC);

    CREATE INDEX IX_AgentRequestLogs_ConversationId
        ON dbo.AgentRequestLogs (ConversationId)
        WHERE ConversationId IS NOT NULL;

    CREATE INDEX IX_AgentRequestLogs_CorrelationId
        ON dbo.AgentRequestLogs (CorrelationId);
END
GO

IF OBJECT_ID(N'dbo.Messages', N'U') IS NOT NULL
   AND OBJECT_ID(N'dbo.AgentRequestLogs', N'U') IS NOT NULL
   AND NOT EXISTS (
        SELECT 1
        FROM sys.foreign_keys
        WHERE name = N'FK_Messages_AgentRequestLogs'
          AND parent_object_id = OBJECT_ID(N'dbo.Messages', N'U'))
BEGIN
    ALTER TABLE dbo.Messages
        ADD CONSTRAINT FK_Messages_AgentRequestLogs
        FOREIGN KEY (AgentRequestLogId) REFERENCES dbo.AgentRequestLogs (Id);
END
GO
