-- One active conversation thread per Subscriber (MVP).
-- Rows are created only when the first accepted Message is persisted.

IF OBJECT_ID(N'dbo.Conversations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.Conversations
    (
        Id                      uniqueidentifier NOT NULL
            CONSTRAINT PK_Conversations PRIMARY KEY DEFAULT NEWSEQUENTIALID(),
        SubscriberId            uniqueidentifier NOT NULL
            CONSTRAINT FK_Conversations_Subscribers REFERENCES dbo.Subscribers (Id),
        StartedAt               datetime2(7)     NOT NULL
            CONSTRAINT DF_Conversations_StartedAt DEFAULT (SYSUTCDATETIME()),
        LastMessageAt           datetime2(7)     NOT NULL
            CONSTRAINT DF_Conversations_LastMessageAt DEFAULT (SYSUTCDATETIME()),
        FoundryConversationId   nvarchar(100)    NULL,
        FoundryLastResponseId   nvarchar(100)    NULL
    );

    CREATE UNIQUE INDEX UX_Conversations_SubscriberId
        ON dbo.Conversations (SubscriberId);
END
GO
