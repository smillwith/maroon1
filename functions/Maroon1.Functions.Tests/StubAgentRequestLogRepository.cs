using Maroon1.Persistence;

namespace Maroon1.Functions.Tests;

internal sealed class StubAgentRequestLogRepository : IAgentRequestLogRepository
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
        return Task.FromResult(row is null ? null : Clone(row));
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