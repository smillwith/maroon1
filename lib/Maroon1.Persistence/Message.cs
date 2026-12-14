namespace Maroon1.Persistence;

public sealed class Message
{
    public Guid Id { get; set; }

    public Guid ConversationId { get; set; }

    public string Direction { get; set; } = "";

    public string Channel { get; set; } = "";

    public string Body { get; set; } = "";

    public string? TwilioMessageSid { get; set; }

    public Guid? AgentRequestLogId { get; set; }

    public DateTime CreatedAt { get; set; }
}
