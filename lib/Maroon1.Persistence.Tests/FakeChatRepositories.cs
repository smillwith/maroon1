namespace Maroon1.Persistence.Tests;

internal sealed class FakeConversationRepository : IConversationRepository
{
    public Dictionary<Guid, Conversation> ById { get; } = new();

    public Task<Conversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(ById.TryGetValue(id, out var row) ? Clone(row) : null);

    public Task<Conversation?> GetBySubscriberAndChatAgentIdAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default)
    {
        var row = ById.Values.SingleOrDefault(c =>
            c.SubscriberId == subscriberId
            && string.Equals(c.ChatAgentId, chatAgentId, StringComparison.Ordinal));
        return Task.FromResult(row is null ? null : Clone(row));
    }

    public Task<Guid> InsertAsync(Conversation conversation, CancellationToken cancellationToken = default)
    {
        conversation.Id = conversation.Id == Guid.Empty ? Guid.NewGuid() : conversation.Id;
        ById[conversation.Id] = Clone(conversation);
        return Task.FromResult(conversation.Id);
    }

    public Task UpdateActivityAsync(
        Guid conversationId,
        DateTime lastMessageAt,
        string? foundryConversationId = null,
        string? foundryLastResponseId = null,
        CancellationToken cancellationToken = default)
    {
        var row = ById[conversationId];
        row.LastMessageAt = lastMessageAt;
        if (foundryConversationId is not null)
        {
            row.FoundryConversationId = foundryConversationId;
        }

        if (foundryLastResponseId is not null)
        {
            row.FoundryLastResponseId = foundryLastResponseId;
        }

        return Task.CompletedTask;
    }

    private static Conversation Clone(Conversation c) => new()
    {
        Id = c.Id,
        SubscriberId = c.SubscriberId,
        ChatAgentId = c.ChatAgentId,
        StartedAt = c.StartedAt,
        LastMessageAt = c.LastMessageAt,
        FoundryConversationId = c.FoundryConversationId,
        FoundryLastResponseId = c.FoundryLastResponseId,
    };
}

internal sealed class FakeMessageRepository : IMessageRepository
{
    public List<Message> Items { get; } = [];

    public Task<bool> ExistsByTwilioMessageSidAsync(string twilioMessageSid, CancellationToken cancellationToken = default) =>
        Task.FromResult(Items.Any(m => m.TwilioMessageSid == twilioMessageSid));

    public Task<Message?> GetByTwilioMessageSidAsync(string twilioMessageSid, CancellationToken cancellationToken = default)
    {
        var row = Items.SingleOrDefault(m => m.TwilioMessageSid == twilioMessageSid);
        return Task.FromResult(row is null ? null : Clone(row));
    }

    public Task<Guid> InsertAsync(Message message, CancellationToken cancellationToken = default)
    {
        message.Id = message.Id == Guid.Empty ? Guid.NewGuid() : message.Id;
        Items.Add(Clone(message));
        return Task.FromResult(message.Id);
    }

    public Task<IReadOnlyList<Message>> ListRecentByConversationAsync(
        Guid conversationId,
        int take,
        CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Message> rows = Items
            .Where(m => m.ConversationId == conversationId)
            .OrderByDescending(m => m.CreatedAt)
            .Take(take)
            .Select(Clone)
            .ToList();
        return Task.FromResult(rows);
    }

    private static Message Clone(Message m) => new()
    {
        Id = m.Id,
        ConversationId = m.ConversationId,
        Direction = m.Direction,
        Channel = m.Channel,
        Body = m.Body,
        TwilioMessageSid = m.TwilioMessageSid,
        AgentRequestLogId = m.AgentRequestLogId,
        CreatedAt = m.CreatedAt,
    };
}

internal sealed class FakeAgentRequestLogRepository : IAgentRequestLogRepository
{
    public List<AgentRequestLog> Items { get; } = [];

    public Task<Guid> InsertAsync(AgentRequestLogInsert log, CancellationToken cancellationToken = default)
    {
        var id = Guid.NewGuid();
        Items.Add(new AgentRequestLog
        {
            Id = id,
            SubscriberId = log.SubscriberId,
            ConversationId = log.ConversationId,
            ChatAgentId = log.ChatAgentId,
            Channel = log.Channel.ToString(),
            CorrelationId = log.CorrelationId,
            Status = log.Status,
            RequestBody = log.RequestBody,
            ResponseBody = log.ResponseBody,
            FoundryConversationId = log.FoundryConversationId,
            FoundryResponseId = log.FoundryResponseId,
            Error = log.Error,
            CreatedAt = DateTime.UtcNow,
            CompletedAt = log.Status == AgentRequestStatus.Pending ? null : DateTime.UtcNow,
        });
        return Task.FromResult(id);
    }

    public Task CompleteAsync(AgentRequestLogComplete complete, CancellationToken cancellationToken = default)
    {
        var row = Items.Single(l => l.Id == complete.Id);
        row.Status = complete.Status;
        row.ResponseBody = complete.ResponseBody;
        row.Error = complete.Error;
        row.FoundryConversationId = complete.FoundryConversationId ?? row.FoundryConversationId;
        row.FoundryResponseId = complete.FoundryResponseId ?? row.FoundryResponseId;
        row.CompletedAt = complete.CompletedAt;
        return Task.CompletedTask;
    }

    public Task<AgentRequestLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var row = Items.SingleOrDefault(l => l.Id == id);
        if (row is null)
        {
            return Task.FromResult<AgentRequestLog?>(null);
        }

        return Task.FromResult<AgentRequestLog?>(Clone(row));
    }

    public Task<AgentRequestLog?> GetLatestOpenForSubscriberAgentAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default)
    {
        var row = Items
            .Where(l =>
                l.SubscriberId == subscriberId
                && string.Equals(l.ChatAgentId, chatAgentId, StringComparison.Ordinal)
                && l.CompletedAt is null)
            .OrderByDescending(l => l.CreatedAt)
            .FirstOrDefault();
        return Task.FromResult(row is null ? null : Clone(row));
    }

    private static AgentRequestLog Clone(AgentRequestLog l) => new()
    {
        Id = l.Id,
        SubscriberId = l.SubscriberId,
        ConversationId = l.ConversationId,
        ChatAgentId = l.ChatAgentId,
        Channel = l.Channel,
        CorrelationId = l.CorrelationId,
        Status = l.Status,
        RequestBody = l.RequestBody,
        ResponseBody = l.ResponseBody,
        FoundryConversationId = l.FoundryConversationId,
        FoundryResponseId = l.FoundryResponseId,
        Error = l.Error,
        CreatedAt = l.CreatedAt,
        CompletedAt = l.CompletedAt,
    };
}