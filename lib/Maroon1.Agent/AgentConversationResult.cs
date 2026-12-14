namespace Maroon1.Agent;

public sealed record AgentConversationResult(
    string Answer,
    string ConversationId,
    string ResponseId,
    string ResponseStatus);