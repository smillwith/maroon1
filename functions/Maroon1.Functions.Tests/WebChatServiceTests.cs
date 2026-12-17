using Maroon1.Functions.Chat;
using Maroon1.Persistence;

namespace Maroon1.Functions.Tests;

public class WebChatServiceTests
{
    [Fact]
    public async Task EnqueueSend_appends_inbound_and_does_not_call_agent()
    {
        var store = new RecordingChatStore();
        var work = new MemoryWorkItems();
        var service = new WebChatService(store, work);

        var subscriberId = Guid.NewGuid();
        var response = await service.EnqueueSendAsync(subscriberId, "Hello", Guid.NewGuid(), CancellationToken.None);

        Assert.Equal(ChatWorkItemStatus.Queued, response.AgentStatus);
        Assert.Single(response.Messages);
        Assert.Equal("user", response.Messages[0].Role);
        Assert.Equal("Hello", response.Messages[0].Body);
        Assert.Equal(ChatWorkItemStatus.Queued, Assert.Single(response.Pending).Status);
        Assert.Single(work.Items);
        Assert.Equal(1, store.AppendCount);
    }

    [Fact]
    public async Task List_includes_pending_work()
    {
        var store = new RecordingChatStore();
        var work = new MemoryWorkItems();
        var subscriberId = Guid.NewGuid();
        await store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            subscriberId, MessageDirection.Inbound, MessageChannel.Web, "Hi"));
        await work.EnqueueAsync(new ChatWorkItemEnqueue(
            subscriberId, Guid.NewGuid(), MessageChannel.Web, "Hi", Guid.NewGuid()));

        var service = new WebChatService(store, work);
        var response = await service.ListAsync(subscriberId, CancellationToken.None);

        Assert.Equal(ChatWorkItemStatus.Queued, response.AgentStatus);
        Assert.Single(response.Pending);
    }

    private sealed class RecordingChatStore : IChatStore
    {
        public List<Message> Messages { get; } = [];

        public int AppendCount { get; private set; }

        public Task CompleteAgentAttemptAsync(AgentRequestLogComplete complete, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<Conversation?> GetActiveConversationAsync(Guid subscriberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<Conversation?>(null);

        public Task<IReadOnlyList<Message>> ListRecentMessagesAsync(
            Guid subscriberId,
            int take = IChatStore.DefaultRecentMessageTake,
            CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<Message>>(Messages.TakeLast(take).ToList());

        public Task<IReadOnlyList<Message>> ListRecentMessagesByConversationAsync(
            Guid conversationId,
            int take = IChatStore.DefaultRecentMessageTake,
            CancellationToken cancellationToken = default) =>
            ListRecentMessagesAsync(Guid.Empty, take, cancellationToken);

        public Task<Guid> LogAgentAttemptAsync(AgentRequestLogInsert log, CancellationToken cancellationToken = default) =>
            Task.FromResult(Guid.NewGuid());

        public Task<AppendAcceptedMessageResult?> TryAppendAcceptedMessageAsync(
            AcceptedMessageInsert message,
            CancellationToken cancellationToken = default)
        {
            AppendCount++;
            var conversation = new Conversation { Id = Guid.NewGuid(), SubscriberId = message.SubscriberId };
            var row = new Message
            {
                Id = Guid.NewGuid(),
                ConversationId = conversation.Id,
                Direction = message.Direction.ToString(),
                Channel = message.Channel.ToString(),
                Body = message.Body,
                CreatedAt = DateTime.UtcNow,
            };
            Messages.Add(row);
            return Task.FromResult<AppendAcceptedMessageResult?>(
                new AppendAcceptedMessageResult(conversation, row, true, false));
        }
    }

    private sealed class MemoryWorkItems : IChatWorkItemRepository
    {
        public List<ChatWorkItem> Items { get; } = [];

        public Task<ChatWorkItem> EnqueueAsync(ChatWorkItemEnqueue item, CancellationToken cancellationToken = default)
        {
            var row = new ChatWorkItem
            {
                Id = Guid.NewGuid(),
                SubscriberId = item.SubscriberId,
                InboundMessageId = item.InboundMessageId,
                Channel = item.Channel.ToString(),
                Body = item.Body,
                CorrelationId = item.CorrelationId,
                Status = ChatWorkItemStatus.Queued,
                CreatedAtUtc = DateTime.UtcNow,
            };
            Items.Add(row);
            return Task.FromResult(row);
        }

        public Task<ChatWorkItem?> DequeueAsync(int leaseSeconds = 600, CancellationToken cancellationToken = default)
        {
            var row = Items.FirstOrDefault(i => i.Status == ChatWorkItemStatus.Queued);
            if (row is null)
            {
                return Task.FromResult<ChatWorkItem?>(null);
            }

            row.Status = ChatWorkItemStatus.Processing;
            return Task.FromResult<ChatWorkItem?>(row);
        }

        public Task CompleteAsync(Guid id, Guid? agentRequestLogId = null, CancellationToken cancellationToken = default)
        {
            Items.Single(i => i.Id == id).Status = ChatWorkItemStatus.Completed;
            return Task.CompletedTask;
        }

        public Task FailAsync(
            Guid id,
            string? lastError,
            Guid? agentRequestLogId = null,
            CancellationToken cancellationToken = default)
        {
            var row = Items.Single(i => i.Id == id);
            row.Status = ChatWorkItemStatus.Failed;
            row.LastError = lastError;
            return Task.CompletedTask;
        }

        public Task<IReadOnlyList<ChatWorkItem>> ListPendingBySubscriberAsync(
            Guid subscriberId,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<ChatWorkItem> rows = Items
                .Where(i =>
                    i.SubscriberId == subscriberId
                    && (i.Status == ChatWorkItemStatus.Queued || i.Status == ChatWorkItemStatus.Processing))
                .ToList();
            return Task.FromResult(rows);
        }
    }
}
