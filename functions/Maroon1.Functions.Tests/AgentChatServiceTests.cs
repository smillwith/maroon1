using Maroon1.Agent;
using Maroon1.Functions.Chat;
using Maroon1.Persistence;
using Microsoft.Extensions.Logging.Abstractions;

namespace Maroon1.Functions.Tests;

public class AgentChatServiceTests
{
    private const string TestAgentId = ChatAgentIds.Default;

    [Fact]
    public async Task Reuses_foundry_ids_and_appends_accepted_outbound()
    {
        var subscriberId = Guid.NewGuid();
        var store = new FakeChatStore();
        store.Conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            SubscriberId = subscriberId,
            ChatAgentId = TestAgentId,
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
                Assert.Equal("foundry-test", request.FoundryAgentName);
                return new AgentInvocationResult("conv-keep", "resp-2", "Completed", "Hello there", "raw-ok");
            },
        };

        var service = CreateService(store, agent);
        var result = await service.GenerateAcceptedReplyAsync(
            subscriberId,
            TestAgentId,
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
        store.Conversation = new Conversation { Id = Guid.NewGuid(), SubscriberId = subscriberId, ChatAgentId = TestAgentId };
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

        var service = CreateService(store, agent);
        var result = await service.GenerateAcceptedReplyAsync(
            subscriberId,
            TestAgentId,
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
    public async Task ProcessPendingTurnAsync_reuses_existing_log_and_is_idempotent_when_complete()
    {
        var subscriberId = Guid.NewGuid();
        var store = new FakeChatStore();
        store.Conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            SubscriberId = subscriberId,
            ChatAgentId = TestAgentId,
        };
        store.Messages.Add(new Message
        {
            ConversationId = store.Conversation.Id,
            Direction = nameof(MessageDirection.Inbound),
            Body = "Hi",
            CreatedAt = DateTime.UtcNow,
        });

        var invokeCount = 0;
        var agent = new FakeAgentClient
        {
            OnInvoke = _ =>
            {
                invokeCount++;
                return new AgentInvocationResult("c1", "r1", "Completed", "Hello there", "raw");
            },
        };

        var service = CreateService(store, agent);
        var correlationId = Guid.NewGuid();
        var logId = await service.CreatePendingWebTurnAsync(subscriberId, TestAgentId, "Hi", correlationId);

        var first = await service.ProcessPendingTurnAsync(logId);
        Assert.Equal(AgentRequestStatus.Accepted, first.Status);
        Assert.Equal(1, invokeCount);
        Assert.Contains(store.Messages, m => m.Direction == nameof(MessageDirection.Outbound));

        var second = await service.ProcessPendingTurnAsync(logId);
        Assert.Equal(AgentRequestStatus.Accepted, second.Status);
        Assert.Equal(1, invokeCount);
    }

    [Fact]
    public async Task Blocked_response_is_logged_and_not_appended_to_messages()
    {
        var subscriberId = Guid.NewGuid();
        var store = new FakeChatStore();
        store.Conversation = new Conversation { Id = Guid.NewGuid(), SubscriberId = subscriberId, ChatAgentId = TestAgentId };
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

        var service = CreateService(store, agent);
        var result = await service.GenerateAcceptedReplyAsync(
            subscriberId,
            TestAgentId,
            "secret",
            MessageChannel.Sms,
            Guid.NewGuid());

        Assert.Equal(AgentRequestStatus.Blocked, result.Status);
        Assert.Null(result.Answer);
        Assert.DoesNotContain(store.Messages, m => m.Direction == nameof(MessageDirection.Outbound));
        Assert.Equal(AgentRequestStatus.Blocked, store.Completed.Single().Status);
        Assert.Equal("content_filter", store.Completed.Single().ResponseBody);
    }

    private static AgentChatService CreateService(IChatStore store, IAgentConversationClient agent)
    {
        if (store is FakeChatStore fakeStore)
        {
            return new AgentChatService(
                fakeStore,
                fakeStore.Logs,
                new MessageProtector(),
                new NoOpMessageKeyProvider(),
                agent,
                new FakeChatAgentRepository(),
                NullLogger<AgentChatService>.Instance);
        }

        var logs = new StubAgentRequestLogRepository();
        return new AgentChatService(
            store,
            logs,
            new MessageProtector(),
            new NoOpMessageKeyProvider(),
            agent,
            new FakeChatAgentRepository(),
            NullLogger<AgentChatService>.Instance);
    }

    private sealed class NoOpMessageKeyProvider : ISubscriberMessageKeyProvider
    {
        public Task<byte[]?> GetKeyAsync(Guid subscriberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<byte[]?>(null);
    }

    [Fact]
    public async Task GenerateAcceptedReply_decrypts_protected_history_for_foundry()
    {
        var subscriberId = Guid.NewGuid();
        var keyBase64 = MessageProtectionKeyGenerator.CreateBase64();
        var key = MessageProtectionKeyGenerator.TryParseBase64(keyBase64)!;
        var protector = new MessageProtector();
        var store = new FakeChatStore();
        store.Conversation = new Conversation
        {
            Id = Guid.NewGuid(),
            SubscriberId = subscriberId,
            ChatAgentId = TestAgentId,
        };
        store.Messages.Add(new Message
        {
            ConversationId = store.Conversation.Id,
            Direction = nameof(MessageDirection.Inbound),
            Body = protector.Protect(key, "Hi"),
            CreatedAt = DateTime.UtcNow,
        });

        string? capturedInput = null;
        var agent = new FakeAgentClient
        {
            OnInvoke = request =>
            {
                capturedInput = request.InputText;
                return new AgentInvocationResult("c1", "r1", "Completed", "Hello there", "raw");
            },
        };

        var service = new AgentChatService(
            store,
            store.Logs,
            protector,
            new FixedMessageKeyProvider(key),
            agent,
            new FakeChatAgentRepository(),
            NullLogger<AgentChatService>.Instance);

        await service.GenerateAcceptedReplyAsync(
            subscriberId,
            TestAgentId,
            "Hi",
            MessageChannel.Web,
            Guid.NewGuid());

        Assert.Contains("Subscriber: Hi", capturedInput, StringComparison.Ordinal);
    }

    private sealed class FixedMessageKeyProvider(byte[] key) : ISubscriberMessageKeyProvider
    {
        public Task<byte[]?> GetKeyAsync(Guid subscriberId, CancellationToken cancellationToken = default) =>
            Task.FromResult<byte[]?>(key);
    }

    private sealed class FakeChatAgentRepository : IChatAgentRepository
    {
        public Task<IReadOnlyList<ChatAgent>> ListActiveAsync(CancellationToken cancellationToken = default) =>
            Task.FromResult<IReadOnlyList<ChatAgent>>([DefaultAgent()]);

        public Task<ChatAgent?> GetByIdAsync(string id, CancellationToken cancellationToken = default) =>
            Task.FromResult(string.Equals(id, TestAgentId, StringComparison.Ordinal) ? DefaultAgent() : null);

        private static ChatAgent DefaultAgent() => new()
        {
            Id = TestAgentId,
            DisplayName = "Test",
            Description = "",
            FoundryAgentName = "foundry-test",
            IsActive = true,
        };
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
        public FakeChatStore() => Logs = new StubAgentRequestLogRepository();

        public StubAgentRequestLogRepository Logs { get; }

        public Conversation? Conversation { get; set; }

        public List<Message> Messages { get; } = [];

        public List<string> LoggedRequests { get; } = [];

        public List<AgentRequestLogComplete> Completed { get; } = [];

        public Task CompleteAgentAttemptAsync(AgentRequestLogComplete complete, CancellationToken cancellationToken = default)
        {
            Completed.Add(complete);
            return Logs.CompleteAsync(complete, cancellationToken);
        }

        public Task<Conversation?> GetActiveConversationAsync(
            Guid subscriberId,
            string chatAgentId,
            CancellationToken cancellationToken = default) =>
            Task.FromResult(Conversation);

        public Task<IReadOnlyList<Message>> ListRecentMessagesAsync(
            Guid subscriberId,
            string chatAgentId,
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
            ListRecentMessagesAsync(Guid.Empty, "", take, cancellationToken);

        public async Task<Guid> LogAgentAttemptAsync(AgentRequestLogInsert log, CancellationToken cancellationToken = default)
        {
            LoggedRequests.Add(log.RequestBody ?? "");
            return await Logs.InsertAsync(log, cancellationToken);
        }

        public Task<AppendAcceptedMessageResult?> TryAppendAcceptedMessageAsync(
            AcceptedMessageInsert message,
            CancellationToken cancellationToken = default)
        {
            Conversation ??= new Conversation
            {
                Id = Guid.NewGuid(),
                SubscriberId = message.SubscriberId,
                ChatAgentId = message.ChatAgentId,
            };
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