using Maroon1.Persistence;

namespace Maroon1.Functions.Chat;

public static class ChatAgentTurnQueues
{
    public const string DefaultQueueName = "chat-agent-turns";
}

public sealed class ChatAgentTurnQueueMessage
{
    public Guid AgentRequestLogId { get; set; }

    public Guid SubscriberId { get; set; }

    public string ChatAgentId { get; set; } = "";

    public Guid CorrelationId { get; set; }

    public string Channel { get; set; } = nameof(MessageChannel.Web);
}