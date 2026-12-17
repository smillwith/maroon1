namespace Maroon1.Persistence;

public sealed class ChatWorkItem
{
    public Guid Id { get; set; }

    public Guid SubscriberId { get; set; }

    public Guid InboundMessageId { get; set; }

    public string Channel { get; set; } = "";

    public string Body { get; set; } = "";

    public Guid CorrelationId { get; set; }

    public string Status { get; set; } = "";

    public int AttemptCount { get; set; }

    public DateTime? LockedAtUtc { get; set; }

    public DateTime? LeaseExpiresAtUtc { get; set; }

    public Guid? AgentRequestLogId { get; set; }

    public string? LastError { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime? CompletedAtUtc { get; set; }
}

public sealed record ChatWorkItemEnqueue(
    Guid SubscriberId,
    Guid InboundMessageId,
    MessageChannel Channel,
    string Body,
    Guid CorrelationId);
