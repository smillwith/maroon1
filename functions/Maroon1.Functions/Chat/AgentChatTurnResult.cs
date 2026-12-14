namespace Maroon1.Functions.Chat;

public sealed record AgentChatTurnResult(
    string Status,
    string? Answer,
    Guid? AgentRequestLogId,
    string? FoundryConversationId,
    string? FoundryResponseId);
