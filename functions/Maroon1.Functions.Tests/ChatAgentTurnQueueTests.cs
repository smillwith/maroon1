using Maroon1.Functions.Chat;
using Maroon1.Persistence;

namespace Maroon1.Functions.Tests;

public class ChatAgentTurnQueueTests
{
    [Fact]
    public async Task Fake_queue_records_enqueued_turn()
    {
        var queue = new FakeChatAgentTurnQueue();
        var message = new ChatAgentTurnQueueMessage
        {
            AgentRequestLogId = Guid.NewGuid(),
            SubscriberId = Guid.NewGuid(),
            ChatAgentId = ChatAgentIds.Default,
            CorrelationId = Guid.NewGuid(),
            Channel = nameof(MessageChannel.Web),
        };

        await queue.EnqueueAsync(message);

        var enqueued = Assert.Single(queue.Messages);
        Assert.Equal(message.AgentRequestLogId, enqueued.AgentRequestLogId);
    }

    internal sealed class FakeChatAgentTurnQueue : IChatAgentTurnQueue
    {
        public List<ChatAgentTurnQueueMessage> Messages { get; } = [];

        public Task EnqueueAsync(ChatAgentTurnQueueMessage message, CancellationToken cancellationToken = default)
        {
            Messages.Add(message);
            return Task.CompletedTask;
        }
    }
}