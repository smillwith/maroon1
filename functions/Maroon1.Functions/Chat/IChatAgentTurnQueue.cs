namespace Maroon1.Functions.Chat;

public interface IChatAgentTurnQueue
{
    Task EnqueueAsync(ChatAgentTurnQueueMessage message, CancellationToken cancellationToken = default);
}