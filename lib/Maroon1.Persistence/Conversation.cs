namespace Maroon1.Persistence;

public sealed class Conversation
{
    public Guid Id { get; set; }

    public Guid SubscriberId { get; set; }

    public string ChatAgentId { get; set; } = "";

    public DateTime StartedAt { get; set; }

    public DateTime LastMessageAt { get; set; }

    public string? FoundryConversationId { get; set; }

    public string? FoundryLastResponseId { get; set; }
}
