namespace Maroon1.Persistence;

public sealed record AcceptedMessageInsert(
    Guid SubscriberId,
    string ChatAgentId,
    MessageDirection Direction,
    MessageChannel Channel,
    string Body,
    string? TwilioMessageSid = null,
    Guid? AgentRequestLogId = null,
    string? FoundryConversationId = null,
    string? FoundryLastResponseId = null);
