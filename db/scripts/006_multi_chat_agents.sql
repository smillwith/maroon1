-- Selectable chat agents catalog, per-agent conversation threads, agent id on request logs.
-- Seed id 'default'; align FoundryAgentName with the Foundry portal after deploy.

IF OBJECT_ID(N'dbo.ChatAgents', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ChatAgents
    (
        Id                  nvarchar(50)     NOT NULL
            CONSTRAINT PK_ChatAgents PRIMARY KEY,
        DisplayName         nvarchar(200)    NOT NULL,
        Description         nvarchar(2000)   NOT NULL
            CONSTRAINT DF_ChatAgents_Description DEFAULT (N''),
        FoundryAgentName    nvarchar(200)    NOT NULL,
        IsActive            bit              NOT NULL
            CONSTRAINT DF_ChatAgents_IsActive DEFAULT (1),
        SortOrder           int              NOT NULL
            CONSTRAINT DF_ChatAgents_SortOrder DEFAULT (0),
        CreatedAtUtc        datetime2(7)     NOT NULL
            CONSTRAINT DF_ChatAgents_CreatedAtUtc DEFAULT (SYSUTCDATETIME())
    );
END
GO

IF NOT EXISTS (SELECT 1 FROM dbo.ChatAgents WHERE Id = N'default')
BEGIN
    INSERT INTO dbo.ChatAgents (Id, DisplayName, Description, FoundryAgentName, IsActive, SortOrder)
    VALUES (
        N'agent1',
        N'Agent 1',
        N'Default chat agent. Chat about things that are important to you.',
        N'cool-agent-g1rq71dmjk',
        1,
        0);
INSERT INTO dbo.ChatAgents (Id, DisplayName, Description, FoundryAgentName, IsActive, SortOrder)
    VALUES (
        N'agent2',
        N'Agent 2',
        N'A more tailored agent designed for specific purposes.',
        N'cool-agent-xv04hw2fjr',
        1,
        0);
END
GO

IF OBJECT_ID(N'dbo.Conversations', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Conversations', N'ChatAgentId') IS NULL
BEGIN
    ALTER TABLE dbo.Conversations
        ADD ChatAgentId nvarchar(50) NULL;
END
GO

IF OBJECT_ID(N'dbo.Conversations', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Conversations', N'ChatAgentId') IS NOT NULL
BEGIN
    UPDATE dbo.Conversations
    SET ChatAgentId = N'agent1'
    WHERE ChatAgentId IS NULL;

    IF EXISTS (
        SELECT 1
        FROM sys.columns c
        JOIN sys.tables t ON t.object_id = c.object_id
        WHERE t.name = N'Conversations'
          AND c.name = N'ChatAgentId'
          AND c.is_nullable = 1)
    BEGIN
        ALTER TABLE dbo.Conversations
            ALTER COLUMN ChatAgentId nvarchar(50) NOT NULL;
    END
END
GO

IF OBJECT_ID(N'dbo.Conversations', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.foreign_keys
       WHERE name = N'FK_Conversations_ChatAgents'
         AND parent_object_id = OBJECT_ID(N'dbo.Conversations'))
BEGIN
    ALTER TABLE dbo.Conversations
        ADD CONSTRAINT FK_Conversations_ChatAgents
        FOREIGN KEY (ChatAgentId) REFERENCES dbo.ChatAgents (Id);
END
GO

IF EXISTS (
    SELECT 1 FROM sys.indexes
    WHERE name = N'UX_Conversations_SubscriberId'
      AND object_id = OBJECT_ID(N'dbo.Conversations'))
BEGIN
    DROP INDEX UX_Conversations_SubscriberId ON dbo.Conversations;
END
GO

IF OBJECT_ID(N'dbo.Conversations', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.indexes
       WHERE name = N'UX_Conversations_SubscriberId_ChatAgentId'
         AND object_id = OBJECT_ID(N'dbo.Conversations'))
BEGIN
    CREATE UNIQUE INDEX UX_Conversations_SubscriberId_ChatAgentId
        ON dbo.Conversations (SubscriberId, ChatAgentId);
END
GO

IF OBJECT_ID(N'dbo.Subscribers', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.Subscribers', N'LastChatAgentId') IS NULL
BEGIN
    ALTER TABLE dbo.Subscribers
        ADD LastChatAgentId nvarchar(50) NULL;
END
GO

IF OBJECT_ID(N'dbo.Subscribers', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.foreign_keys
       WHERE name = N'FK_Subscribers_ChatAgents_LastChatAgentId'
         AND parent_object_id = OBJECT_ID(N'dbo.Subscribers'))
BEGIN
    ALTER TABLE dbo.Subscribers
        ADD CONSTRAINT FK_Subscribers_ChatAgents_LastChatAgentId
        FOREIGN KEY (LastChatAgentId) REFERENCES dbo.ChatAgents (Id);
END
GO

IF OBJECT_ID(N'dbo.AgentRequestLogs', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.AgentRequestLogs', N'ChatAgentId') IS NULL
BEGIN
    ALTER TABLE dbo.AgentRequestLogs
        ADD ChatAgentId nvarchar(50) NULL;
END
GO

IF OBJECT_ID(N'dbo.AgentRequestLogs', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.foreign_keys
       WHERE name = N'FK_AgentRequestLogs_ChatAgents'
         AND parent_object_id = OBJECT_ID(N'dbo.AgentRequestLogs'))
BEGIN
    ALTER TABLE dbo.AgentRequestLogs
        ADD CONSTRAINT FK_AgentRequestLogs_ChatAgents
        FOREIGN KEY (ChatAgentId) REFERENCES dbo.ChatAgents (Id);
END
GO

IF OBJECT_ID(N'dbo.AgentRequestLogs', N'U') IS NOT NULL
   AND NOT EXISTS (
       SELECT 1 FROM sys.indexes
       WHERE name = N'IX_AgentRequestLogs_SubscriberId_ChatAgentId_CreatedAt'
         AND object_id = OBJECT_ID(N'dbo.AgentRequestLogs'))
BEGIN
    CREATE INDEX IX_AgentRequestLogs_SubscriberId_ChatAgentId_CreatedAt
        ON dbo.AgentRequestLogs (SubscriberId, ChatAgentId, CreatedAt DESC);
END
GO