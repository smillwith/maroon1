namespace Maroon1.Persistence;

public sealed class AgentRequestLog
{
    public Guid Id { get; set; }

    public Guid? SubscriberId { get; set; }

    public Guid? ConversationId { get; set; }

    public string? ChatAgentId { get; set; }

    public string Channel { get; set; } = "";

    public Guid CorrelationId { get; set; }

    public string Status { get; set; } = "";

    public string? RequestBody { get; set; }

    public string? ResponseBody { get; set; }

    public string? FoundryConversationId { get; set; }

    public string? FoundryResponseId { get; set; }

    public string? Error { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? CompletedAt { get; set; }
}

public sealed record AgentRequestLogInsert(
    Guid? SubscriberId,
    Guid? ConversationId,
    string? ChatAgentId,
    MessageChannel Channel,
    Guid CorrelationId,
    string Status,
    string? RequestBody,
    string? ResponseBody = null,
    string? FoundryConversationId = null,
    string? FoundryResponseId = null,
    string? Error = null);

public sealed record AgentRequestLogComplete(
    Guid Id,
    string Status,
    string? ResponseBody,
    string? Error,
    string? FoundryConversationId,
    string? FoundryResponseId,
    DateTime CompletedAt);
