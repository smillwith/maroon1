namespace Maroon1.Agent;

public sealed record AgentConversationResult(
    string Answer,
    string ConversationId,
    string RunId,
    string RunStatus);