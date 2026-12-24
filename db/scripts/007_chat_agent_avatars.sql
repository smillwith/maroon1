-- Avatar filename for each chat agent (served from web/public/agents at /agents/…).

IF OBJECT_ID(N'dbo.ChatAgents', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.ChatAgents', N'AvatarFileName') IS NULL
BEGIN
    ALTER TABLE dbo.ChatAgents
        ADD AvatarFileName nvarchar(200) NULL;
END
GO

IF OBJECT_ID(N'dbo.ChatAgents', N'U') IS NOT NULL
   AND COL_LENGTH(N'dbo.ChatAgents', N'AvatarFileName') IS NOT NULL
BEGIN
    UPDATE dbo.ChatAgents
    SET AvatarFileName = CASE Id
        WHEN N'agent1' THEN N'agent1.png'
        WHEN N'agent2' THEN N'agent2.png'
        ELSE AvatarFileName
    END
    WHERE Id IN (N'agent1', N'agent2')
      AND (AvatarFileName IS NULL OR LTRIM(RTRIM(AvatarFileName)) = N'');
END
GO