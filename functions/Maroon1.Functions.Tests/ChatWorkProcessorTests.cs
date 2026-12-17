using Maroon1.Agent;
using Maroon1.Functions.Chat;
using Maroon1.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Maroon1.Functions.Tests;

public class ChatWorkProcessorTests
{
    [Fact]
    public async Task ProcessBatch_dequeues_and_generates_agent_reply()
    {
        var subscriberId = Guid.NewGuid();
        var work = new MemoryWorkItems();
        await work.EnqueueAsync(new ChatWorkItemEnqueue(
            subscriberId,
            Guid.NewGuid(),
            MessageChannel.Web,
            "Hello",
            Guid.NewGuid()));

        var store = new RecordingChatStore(subscriberId);
        var agent = new FakeAgentClient
        {
            OnInvoke = _ => new AgentInvocationResult("c1", "r1", "Completed", "Hi back", "raw"),
        };
        var agentChat = new AgentChatService(store, agent, NullLogger<AgentChatService>.Instance);
        var processor = new ChatWorkProcessor(work, agentChat, NullLogger<ChatWorkProcessor>.Instance);

        var processed = await processor.ProcessBatchAsync();

        Assert.Equal(1, processed);
        Assert.Equal(ChatWorkItemStatus.Completed, work.Items.Single().Status);
        Assert.Contains(store.Messages, m => m.Direction == nameof(MessageDirection.Outbound) && m.Body == "Hi back");
        Assert.Equal(1, agent.Calls);
    }

    [Fact]
    public async Task ProcessBatch_fails_item_when_agent_throws()
    {
        var work = new MemoryWorkItems();
        await work.EnqueueAsync(new ChatWorkItemEnqueue(
            Guid.NewGuid(), Guid.NewGuid(), MessageChannel.Web, "Hello", Guid.NewGuid()));

        var store = new RecordingChatStore(Guid.NewGuid());
        var agent = new FakeAgentClient
        {
            OnInvoke = _ => throw new InvalidOperationException("foundry down"),
        };
        var agentChat = new AgentChatService(store, agent, NullLogger<AgentChatService>.Instance);
        var processor = new ChatWorkProcessor(work, agentChat, NullLogger<ChatWorkProcessor>.Instance);

        var processed = await processor.ProcessBatchAsync();

        Assert.Equal(1, processed);
        Assert.Equal(ChatWorkItemStatus.Failed, work.Items.Single().Status);
        Assert.Contains("foundry down", work.Items.Single().LastError);
    }

    private sealed class FakeAgentClient : IAgentConversationClient
    {
        public int Calls { get; private set; }

        public bool IsConfigured => true;

        public required Func<AgentInvocationRequest, AgentInvocationResult> OnInvoke { get; init; }

        public Task<AgentConversationResult> AskAsync(string question, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<AgentInvocationResult> InvokeAsync(
            AgentInvocationRequest request,
            CancellationToken cancellationToken = default)
        {
            Calls++;
            return Task.FromResult(OnInvoke(request));
        }
    }

    private sealed class RecordingChatStore(Guid subscriberId) : IChatStore
    {
        public Conversation Conversation { get; } = new() { Id = Guid.NewGuid(), SubscriberId = subscriberId };

        public List<Message> Messages { get; } = [];

        public Task CompleteAgentAttemptAsync(AgentRequestLogComplete complete, CancellationToken cancellationToken = default) =>
            Task.CompletedTask;

        public Task<Conversation?> GetActiveConversationAsync(Guid id, CancellationToken cancellationToken = default) =>
            Task.FromResult<Conversation?>(Conversation);

        public Task<IReadOnlyList<Message>> ListRecentMessagesAsync(
            Guid id,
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
            var row = new Message
            {
                Id = Guid.NewGuid(),
                ConversationId = Conversation.Id,
                Direction = message.Direction.ToString(),
                Channel = message.Channel.ToString(),
                Body = message.Body,
                CreatedAt = DateTime.UtcNow,
            };
            Messages.Add(row);
            return Task.FromResult<AppendAcceptedMessageResult?>(
                new AppendAcceptedMessageResult(Conversation, row, false, false));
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
            row.AttemptCount += 1;
            return Task.FromResult<ChatWorkItem?>(row);
        }

        public Task CompleteAsync(Guid id, Guid? agentRequestLogId = null, CancellationToken cancellationToken = default)
        {
            var row = Items.Single(i => i.Id == id);
            row.Status = ChatWorkItemStatus.Completed;
            row.AgentRequestLogId = agentRequestLogId;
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
                .Where(i => i.SubscriberId == subscriberId && i.Status is ChatWorkItemStatus.Queued or ChatWorkItemStatus.Processing)
                .ToList();
            return Task.FromResult(rows);
        }
    }
}
