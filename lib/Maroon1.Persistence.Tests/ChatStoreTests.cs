namespace Maroon1.Persistence.Tests;

public class ChatStoreTests
{
    private readonly FakeConversationRepository _conversations = new();
    private readonly FakeMessageRepository _messages = new();
    private readonly FakeAgentRequestLogRepository _agentLogs = new();
    private readonly FakeSubscriberRepository _subscribers = new();
    private readonly MessageProtector _protector = new();
    private readonly ChatStore _store;

    public ChatStoreTests()
    {
        _store = new ChatStore(
            _conversations,
            _messages,
            _agentLogs,
            _protector,
            new SubscriberMessageKeyProvider(_subscribers));
    }

    [Fact]
    public async Task TryAppendAcceptedMessage_skips_empty_body_without_creating_conversation()
    {
        var result = await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            Guid.NewGuid(),
            ChatAgentIds.Default,
            MessageDirection.Inbound,
            MessageChannel.Sms,
            "   "));

        Assert.Null(result);
        Assert.Empty(_conversations.ById);
        Assert.Empty(_messages.Items);
    }

    [Fact]
    public async Task TryAppendAcceptedMessage_creates_conversation_on_first_accepted_message()
    {
        var subscriberId = Guid.NewGuid();

        var result = await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            subscriberId,
            ChatAgentIds.Default,
            MessageDirection.Inbound,
            MessageChannel.Web,
            "Hello"));

        Assert.NotNull(result);
        Assert.True(result.CreatedConversation);
        Assert.False(result.AlreadyExisted);
        Assert.Equal(subscriberId, result.Conversation.SubscriberId);
        Assert.Equal(ChatAgentIds.Default, result.Conversation.ChatAgentId);
        Assert.Equal("Hello", result.Message.Body);
        Assert.Single(_conversations.ById);
        Assert.Single(_messages.Items);
    }

    [Fact]
    public async Task CompleteAgentAttempt_does_not_write_messages_on_error_or_blocked()
    {
        var subscriberId = Guid.NewGuid();
        var logId = await _store.LogAgentAttemptAsync(new AgentRequestLogInsert(
            subscriberId,
            ConversationId: null,
            ChatAgentIds.Default,
            MessageChannel.Sms,
            Guid.NewGuid(),
            AgentRequestStatus.Pending,
            RequestBody: "hi"));

        await _store.CompleteAgentAttemptAsync(new AgentRequestLogComplete(
            logId,
            AgentRequestStatus.Blocked,
            ResponseBody: "{\"blocked\":true}",
            Error: "content_filter",
            FoundryConversationId: "fc-1",
            FoundryResponseId: "fr-1",
            DateTime.UtcNow));

        Assert.Null(await _store.GetActiveConversationAsync(subscriberId, ChatAgentIds.Default));
        Assert.Empty(_messages.Items);
        Assert.Equal(AgentRequestStatus.Blocked, _agentLogs.Items.Single().Status);
        Assert.Equal(ChatAgentIds.Default, _agentLogs.Items.Single().ChatAgentId);
        Assert.Contains("blocked", _agentLogs.Items.Single().ResponseBody, StringComparison.Ordinal);
    }

    [Fact]
    public async Task TryAppendAcceptedMessage_is_idempotent_for_twilio_sid()
    {
        var subscriberId = Guid.NewGuid();
        var first = await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            subscriberId,
            ChatAgentIds.Default,
            MessageDirection.Inbound,
            MessageChannel.Sms,
            "Hi",
            TwilioMessageSid: "SM123"));
        var second = await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            subscriberId,
            ChatAgentIds.Default,
            MessageDirection.Inbound,
            MessageChannel.Sms,
            "Hi again",
            TwilioMessageSid: "SM123"));

        Assert.NotNull(first);
        Assert.NotNull(second);
        Assert.True(second.AlreadyExisted);
        Assert.Equal(first.Message.Id, second.Message.Id);
        Assert.Single(_messages.Items);
        Assert.Single(_conversations.ById);
    }

    [Fact]
    public async Task ListRecentMessages_returns_oldest_first_capped_at_take()
    {
        var subscriberId = Guid.NewGuid();
        for (var i = 0; i < 25; i++)
        {
            await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
                subscriberId,
                ChatAgentIds.Default,
                MessageDirection.Inbound,
                MessageChannel.Web,
                $"m{i}"));
            _messages.Items[^1].CreatedAt = DateTime.UtcNow.AddSeconds(i);
        }

        var recent = await _store.ListRecentMessagesAsync(subscriberId, ChatAgentIds.Default, take: 20);

        Assert.Equal(20, recent.Count);
        Assert.Equal("m5", recent[0].Body);
        Assert.Equal("m24", recent[^1].Body);
    }

    [Fact]
    public async Task Outbound_accepted_message_stores_foundry_ids_on_conversation()
    {
        var subscriberId = Guid.NewGuid();
        await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            subscriberId,
            ChatAgentIds.Default,
            MessageDirection.Inbound,
            MessageChannel.Sms,
            "Q"));

        var outbound = await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            subscriberId,
            ChatAgentIds.Default,
            MessageDirection.Outbound,
            MessageChannel.Sms,
            "A",
            AgentRequestLogId: Guid.NewGuid(),
            FoundryConversationId: "conv-1",
            FoundryLastResponseId: "resp-1"));

        Assert.NotNull(outbound);
        Assert.Equal("conv-1", outbound.Conversation.FoundryConversationId);
        Assert.Equal("resp-1", outbound.Conversation.FoundryLastResponseId);
    }

    [Fact]
    public async Task Separate_conversations_per_chat_agent()
    {
        var subscriberId = Guid.NewGuid();
        const string otherAgent = "coach";

        await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            subscriberId,
            ChatAgentIds.Default,
            MessageDirection.Inbound,
            MessageChannel.Web,
            "default-msg"));

        await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            subscriberId,
            otherAgent,
            MessageDirection.Inbound,
            MessageChannel.Web,
            "coach-msg"));

        Assert.Equal(2, _conversations.ById.Count);

        var defaultMessages = await _store.ListRecentMessagesAsync(subscriberId, ChatAgentIds.Default);
        var coachMessages = await _store.ListRecentMessagesAsync(subscriberId, otherAgent);

        Assert.Single(defaultMessages);
        Assert.Equal("default-msg", defaultMessages[0].Body);
        Assert.Single(coachMessages);
        Assert.Equal("coach-msg", coachMessages[0].Body);
    }

    [Fact]
    public async Task TryAppendAcceptedMessage_stores_protected_body_when_subscriber_has_key()
    {
        var subscriberId = Guid.NewGuid();
        var keyBase64 = MessageProtectionKeyGenerator.CreateBase64();
        _subscribers.ById[subscriberId] = new Subscriber
        {
            Id = subscriberId,
            PhoneNumber = "+15555550111",
            MessageProtectionKey = keyBase64,
            IsActive = true,
        };

        await _store.TryAppendAcceptedMessageAsync(new AcceptedMessageInsert(
            subscriberId,
            ChatAgentIds.Default,
            MessageDirection.Inbound,
            MessageChannel.Web,
            "Hello protected"));

        var stored = Assert.Single(_messages.Items);
        Assert.StartsWith(MessageProtector.Prefix, stored.Body, StringComparison.Ordinal);
        var key = MessageProtectionKeyGenerator.TryParseBase64(keyBase64)!;
        Assert.True(_protector.TryUnprotect(key, stored.Body, out var plain));
        Assert.Equal("Hello protected", plain);
    }

    [Fact]
    public async Task GetLatestOpenForSubscriberAgent_returns_newest_pending_log()
    {
        var subscriberId = Guid.NewGuid();
        await _agentLogs.InsertAsync(new AgentRequestLogInsert(
            subscriberId,
            null,
            ChatAgentIds.Default,
            MessageChannel.Web,
            Guid.NewGuid(),
            AgentRequestStatus.Pending,
            "older"));
        await Task.Delay(5);
        var newerId = await _agentLogs.InsertAsync(new AgentRequestLogInsert(
            subscriberId,
            null,
            ChatAgentIds.Default,
            MessageChannel.Web,
            Guid.NewGuid(),
            AgentRequestStatus.Pending,
            "newer"));

        var open = await _agentLogs.GetLatestOpenForSubscriberAgentAsync(subscriberId, ChatAgentIds.Default);

        Assert.NotNull(open);
        Assert.Equal(newerId, open.Id);
        Assert.Equal("newer", open.RequestBody);
    }
}