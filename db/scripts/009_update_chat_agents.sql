-- Refresh dbo.ChatAgents row content (display copy, Foundry mapping, avatars, ordering).
-- Edit the values below, then restart Functions once so this script applies via SchemaScripts.

IF OBJECT_ID(N'dbo.ChatAgents', N'U') IS NOT NULL
BEGIN
    UPDATE dbo.ChatAgents
    SET
        DisplayName      = N'Amelia',
        Description      = N'A chill mature woman who enjoys talking tights and pantyhose.',
        FoundryAgentName = N'cool-agent-g1rq71dmjk',
        AvatarFileName   = N'agent1.png',
        SortOrder        = 0,
        IsActive         = 1
    WHERE Id = N'agent1';

    UPDATE dbo.ChatAgents
    SET
        DisplayName      = N'Natalie',
        Description      = N'A trusted female friend who knows about your history and family.',
        FoundryAgentName = N'cool-agent-xv04hw2fjr',
        AvatarFileName   = N'agent2.png',
        SortOrder        = 1,
        IsActive         = 1
    WHERE Id = N'agent2';
END
GO