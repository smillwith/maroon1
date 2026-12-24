namespace Maroon1.Persistence;

public sealed class ChatStore(
    IConversationRepository conversations,
    IMessageRepository messages,
    IAgentRequestLogRepository agentRequestLogs,
    IMessageProtector messageProtector,
    ISubscriberMessageKeyProvider messageKeys) : IChatStore
{
    public async Task<Guid> LogAgentAttemptAsync(
        AgentRequestLogInsert log,
        CancellationToken cancellationToken = default)
    {
        if (log.SubscriberId is { } subscriberId)
        {
            var key = await messageKeys.GetKeyAsync(subscriberId, cancellationToken);
            if (key is not null)
            {
                log = log with
                {
                    RequestBody = ProtectOptional(key, log.RequestBody),
                    ResponseBody = ProtectOptional(key, log.ResponseBody),
                };
            }
        }

        return await agentRequestLogs.InsertAsync(log, cancellationToken);
    }

    public async Task CompleteAgentAttemptAsync(
        AgentRequestLogComplete complete,
        CancellationToken cancellationToken = default)
    {
        var log = await agentRequestLogs.GetByIdAsync(complete.Id, cancellationToken);
        if (log?.SubscriberId is { } subscriberId)
        {
            var key = await messageKeys.GetKeyAsync(subscriberId, cancellationToken);
            if (key is not null)
            {
                complete = complete with
                {
                    ResponseBody = ProtectOptional(key, complete.ResponseBody),
                };
            }
        }

        await agentRequestLogs.CompleteAsync(complete, cancellationToken);
    }

    public Task<Conversation?> GetActiveConversationAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default) =>
        conversations.GetBySubscriberAndChatAgentIdAsync(subscriberId, chatAgentId, cancellationToken);

    public async Task<AppendAcceptedMessageResult?> TryAppendAcceptedMessageAsync(
        AcceptedMessageInsert message,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(message.Body))
        {
            return null;
        }

        if (string.IsNullOrWhiteSpace(message.ChatAgentId))
        {
            throw new ArgumentException("Chat agent id is required.", nameof(message));
        }

        if (!string.IsNullOrWhiteSpace(message.TwilioMessageSid))
        {
            var existing = await messages.GetByTwilioMessageSidAsync(message.TwilioMessageSid, cancellationToken);
            if (existing is not null)
            {
                var conversation = await conversations.GetByIdAsync(existing.ConversationId, cancellationToken)
                    ?? throw new InvalidOperationException(
                        $"Message {existing.Id} references missing conversation {existing.ConversationId}.");
                return new AppendAcceptedMessageResult(conversation, existing, CreatedConversation: false, AlreadyExisted: true);
            }
        }

        var bodyToStore = message.Body.Trim();
        var key = await messageKeys.GetKeyAsync(message.SubscriberId, cancellationToken);
        if (key is not null)
        {
            bodyToStore = messageProtector.Protect(key, bodyToStore);
        }

        var createdConversation = false;
        var conversationRow = await conversations.GetBySubscriberAndChatAgentIdAsync(
            message.SubscriberId,
            message.ChatAgentId,
            cancellationToken);
        if (conversationRow is null)
        {
            var now = DateTime.UtcNow;
            var id = await conversations.InsertAsync(
                new Conversation
                {
                    SubscriberId = message.SubscriberId,
                    ChatAgentId = message.ChatAgentId,
                    StartedAt = now,
                    LastMessageAt = now,
                },
                cancellationToken);
            conversationRow = await conversations.GetByIdAsync(id, cancellationToken)
                ?? throw new InvalidOperationException($"Conversation {id} was inserted but could not be reloaded.");
            createdConversation = true;
        }

        var createdAt = DateTime.UtcNow;
        var messageRow = new Message
        {
            ConversationId = conversationRow.Id,
            Direction = message.Direction.ToString(),
            Channel = message.Channel.ToString(),
            Body = bodyToStore,
            TwilioMessageSid = string.IsNullOrWhiteSpace(message.TwilioMessageSid) ? null : message.TwilioMessageSid,
            AgentRequestLogId = message.AgentRequestLogId,
            CreatedAt = createdAt,
        };
        messageRow.Id = await messages.InsertAsync(messageRow, cancellationToken);

        var foundryConversationId = message.Direction == MessageDirection.Outbound
            ? message.FoundryConversationId
            : null;
        var foundryLastResponseId = message.Direction == MessageDirection.Outbound
            ? message.FoundryLastResponseId
            : null;

        await conversations.UpdateActivityAsync(
            conversationRow.Id,
            createdAt,
            foundryConversationId,
            foundryLastResponseId,
            cancellationToken);

        conversationRow.LastMessageAt = createdAt;
        if (foundryConversationId is not null)
        {
            conversationRow.FoundryConversationId = foundryConversationId;
        }

        if (foundryLastResponseId is not null)
        {
            conversationRow.FoundryLastResponseId = foundryLastResponseId;
        }

        return new AppendAcceptedMessageResult(conversationRow, messageRow, createdConversation, AlreadyExisted: false);
    }

    public async Task<IReadOnlyList<Message>> ListRecentMessagesAsync(
        Guid subscriberId,
        string chatAgentId,
        int take = IChatStore.DefaultRecentMessageTake,
        CancellationToken cancellationToken = default)
    {
        var conversation = await conversations.GetBySubscriberAndChatAgentIdAsync(subscriberId, chatAgentId, cancellationToken);
        if (conversation is null)
        {
            return [];
        }

        return await ListRecentMessagesByConversationAsync(conversation.Id, take, cancellationToken);
    }

    public async Task<IReadOnlyList<Message>> ListRecentMessagesByConversationAsync(
        Guid conversationId,
        int take = IChatStore.DefaultRecentMessageTake,
        CancellationToken cancellationToken = default)
    {
        var recent = await messages.ListRecentByConversationAsync(conversationId, take, cancellationToken);
        return recent.Reverse().ToList();
    }

    private string? ProtectOptional(byte[] key, string? text) =>
        string.IsNullOrEmpty(text) ? text : messageProtector.Protect(key, text);
}