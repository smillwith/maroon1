using Maroon1.Agent;
using Maroon1.Functions.Chat;
using Maroon1.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Maroon1.Functions.Tests;

public class AgentChatServiceTests
{
    [Fact]
    public async Task Reuses_foundry_ids_and_appends_accepted_outbound()
    {
        var subscriberId = Guid.NewGuid();
        var store = new FakeChatStore();
        store.Conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            SubscriberId = subscriberId,
            FoundryConversationId = "conv-keep",
            FoundryLastResponseId = "resp-keep",
        };
        store.Messages.Add(new Message
        {
            ConversationId = store.Conversation.Id,
            Direction = nameof(MessageDirection.Inbound),
            Body = "Hi",
            CreatedAt = DateTime.UtcNow,
        });

        var agent = new FakeAgentClient
        {
            OnInvoke = request =>
            {
                Assert.Equal("Hi", request.InputText);
                Assert.Equal("conv-keep", request.FoundryConversationId);
                Assert.Equal("resp-keep", request.PreviousResponseId);
                return new AgentInvocationResult("conv-keep", "resp-2", "Completed", "Hello there", "raw-ok");
            },
        };

        var service = new AgentChatService(store, agent, NullLogger<AgentChatService>.Instance);
        var result = await service.GenerateAcceptedReplyAsync(
            subscriberId,
            "Hi",
            MessageChannel.Sms,
            Guid.NewGuid());

        Assert.Equal(AgentRequestStatus.Accepted, result.Status);
        Assert.Equal("Hello there", result.Answer);
        Assert.Contains(store.Messages, m => m.Direction == nameof(MessageDirection.Outbound) && m.Body == "Hello there");
        Assert.DoesNotContain(store.LoggedRequests, r => r.Contains("Summarize", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Recaps_older_history_when_foundry_ids_are_missing()
    {
        var subscriberId = Guid.NewGuid();
        var store = new FakeChatStore();
        store.Conversation = new Conversation { Id = Guid.NewGuid(), SubscriberId = subscriberId };
        for (var i = 0; i < 25; i++)
        {
            store.Messages.Add(new Message
            {
                ConversationId = store.Conversation.Id,
                Direction = nameof(MessageDirection.Inbound),
                Body = $"m{i}",
                CreatedAt = DateTime.UtcNow.AddSeconds(i),
            });
        }

        var prompts = new List<string>();
        var agent = new FakeAgentClient
        {
            OnInvoke = request =>
            {
                prompts.Add(request.InputText);
                Assert.Null(request.FoundryConversationId);
                if (request.InputText.Contains("Summarize", StringComparison.Ordinal))
                {
                    return new AgentInvocationResult("c-recap", "r-recap", "Completed", "Earlier they said m0-m4.", "raw-recap");
                }

                return new AgentInvocationResult("c-new", "r-new", "Completed", "Got it", "raw-turn");
            },
        };

        var service = new AgentChatService(store, agent, NullLogger<AgentChatService>.Instance);
        var result = await service.GenerateAcceptedReplyAsync(
            subscriberId,
            "m24",
            MessageChannel.Sms,
            Guid.NewGuid());

        Assert.Equal(AgentRequestStatus.Accepted, result.Status);
        Assert.Equal(2, prompts.Count);
        Assert.Contains("Summarize", prompts[0], StringComparison.Ordinal);
        Assert.Contains("m0", prompts[0], StringComparison.Ordinal);
        Assert.Contains("[Recap of earlier messages]", prompts[1], StringComparison.Ordinal);
        Assert.Contains("Earlier they said m0-m4.", prompts[1], StringComparison.Ordinal);
        Assert.Contains("[Recent messages]", prompts[1], StringComparison.Ordinal);
        Assert.DoesNotContain("Subscriber: m0", prompts[1], StringComparison.Ordinal);
        Assert.Contains("Subscriber: m24", prompts[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Blocked_response_is_logged_and_not_appended_to_messages()
    {
        var subscriberId = Guid.NewGuid();
        var store = new FakeChatStore();
        store.Conversation = new Conversation { Id = Guid.NewGuid(), SubscriberId = subscriberId };
        store.Messages.Add(new Message
        {
            ConversationId = store.Conversation.Id,
            Direction = nameof(MessageDirection.Inbound),
            Body = "secret",
        });

        var agent = new FakeAgentClient
        {
            OnInvoke = _ => new AgentInvocationResult("c1", "r1", "Incomplete", "", "content_filter"),
        };

        var service = new AgentChatService(store, agent, NullLogger<AgentChatService>.Instance);
        var result = await service.GenerateAcceptedReplyAsync(
            subscriberId,
            "secret",
            MessageChannel.Sms,
            Guid.NewGuid());

        Assert.Equal(AgentRequestStatus.Blocked, result.Status);
        Assert.Null(result.Answer);
        Assert.DoesNotContain(store.Messages, m => m.Direction == nameof(MessageDirection.Outbound));
        Assert.Equal(AgentRequestStatus.Blocked, store.Completed.Single().Status);
        Assert.Equal("content_filter", store.Completed.Single().ResponseBody);
    }

    private sealed class FakeAgentClient : IAgentConversationClient
    {
        public bool IsConfigured => true;

        public required Func<AgentInvocationRequest, AgentInvocationResult> OnInvoke { get; init; }

        public Task<AgentConversationResult> AskAsync(string question, CancellationToken cancellationToken = default) =>
            throw new NotSupportedException();

        public Task<AgentInvocationResult> InvokeAsync(
            AgentInvocationRequest request,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(OnInvoke(request));
    }

    private sealed class FakeChatStore : IChatStore
    {
        public Conversation? Conversation { get; set; }

        public List<Message> Messages { get; } = [];

        public List<string> LoggedRequests { get; } = [];

        public List<AgentRequestLogComplete> Completed { get; } = [];

        public Task CompleteAgentAttemptAsync(AgentRequestLogComplete complete, CancellationToken cancellationToken = default)
        {
            Completed.Add(complete);
            return Task.CompletedTask;
        }

        public Task<Conversation?> GetActiveConversationAsync(Guid subscriberId, CancellationToken cancellationToken = default) =>
            Task.FromResult(Conversation);

        public Task<IReadOnlyList<Message>> ListRecentMessagesAsync(
            Guid subscriberId,
            int take = IChatStore.DefaultRecentMessageTake,
            CancellationToken cancellationToken = default)
        {
            IReadOnlyList<Message> rows = Messages.OrderBy(m => m.CreatedAt).TakeLast(take).ToList();
            return Task.FromResult(rows);
        }

        public Task<IReadOnlyList<Message>> ListRecentMessagesByConversationAsync(
            Guid conversationId,
            int take = IChatStore.DefaultRecentMessageTake,
            CancellationToken cancellationToken = default) =>
            ListRecentMessagesAsync(Guid.Empty, take, cancellationToken);

        public Task<Guid> LogAgentAttemptAsync(AgentRequestLogInsert log, CancellationToken cancellationToken = default)
        {
            LoggedRequests.Add(log.RequestBody ?? "");
            return Task.FromResult(Guid.NewGuid());
        }

        public Task<AppendAcceptedMessageResult?> TryAppendAcceptedMessageAsync(
            AcceptedMessageInsert message,
            CancellationToken cancellationToken = default)
        {
            Conversation ??= new Conversation { Id = Guid.NewGuid(), SubscriberId = message.SubscriberId };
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
            if (message.FoundryConversationId is not null)
            {
                Conversation.FoundryConversationId = message.FoundryConversationId;
            }

            if (message.FoundryLastResponseId is not null)
            {
                Conversation.FoundryLastResponseId = message.FoundryLastResponseId;
            }

            return Task.FromResult<AppendAcceptedMessageResult?>(
                new AppendAcceptedMessageResult(Conversation, row, false, false));
        }
    }
}
