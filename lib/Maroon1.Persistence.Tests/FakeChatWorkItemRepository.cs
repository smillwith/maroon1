namespace Maroon1.Persistence.Tests;

internal sealed class FakeChatWorkItemRepository : IChatWorkItemRepository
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
            AttemptCount = 0,
            CreatedAtUtc = DateTime.UtcNow,
        };
        Items.Add(row);
        return Task.FromResult(Clone(row));
    }

    public Task<ChatWorkItem?> DequeueAsync(int leaseSeconds = 600, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        var row = Items
            .Where(i =>
                i.Status == ChatWorkItemStatus.Queued
                || (i.Status == ChatWorkItemStatus.Processing
                    && i.LeaseExpiresAtUtc is { } expires
                    && expires < now))
            .OrderBy(i => i.CreatedAtUtc)
            .FirstOrDefault();
        if (row is null)
        {
            return Task.FromResult<ChatWorkItem?>(null);
        }

        row.Status = ChatWorkItemStatus.Processing;
        row.AttemptCount += 1;
        row.LockedAtUtc = now;
        row.LeaseExpiresAtUtc = now.AddSeconds(leaseSeconds);
        return Task.FromResult<ChatWorkItem?>(Clone(row));
    }

    public Task CompleteAsync(Guid id, Guid? agentRequestLogId = null, CancellationToken cancellationToken = default)
    {
        var row = Items.Single(i => i.Id == id);
        row.Status = ChatWorkItemStatus.Completed;
        row.AgentRequestLogId = agentRequestLogId ?? row.AgentRequestLogId;
        row.LastError = null;
        row.LeaseExpiresAtUtc = null;
        row.CompletedAtUtc = DateTime.UtcNow;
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
        row.AgentRequestLogId = agentRequestLogId ?? row.AgentRequestLogId;
        row.LeaseExpiresAtUtc = null;
        row.CompletedAtUtc = DateTime.UtcNow;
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
            .OrderBy(i => i.CreatedAtUtc)
            .Select(Clone)
            .ToList();
        return Task.FromResult(rows);
    }

    private static ChatWorkItem Clone(ChatWorkItem i) => new()
    {
        Id = i.Id,
        SubscriberId = i.SubscriberId,
        InboundMessageId = i.InboundMessageId,
        Channel = i.Channel,
        Body = i.Body,
        CorrelationId = i.CorrelationId,
        Status = i.Status,
        AttemptCount = i.AttemptCount,
        LockedAtUtc = i.LockedAtUtc,
        LeaseExpiresAtUtc = i.LeaseExpiresAtUtc,
        AgentRequestLogId = i.AgentRequestLogId,
        LastError = i.LastError,
        CreatedAtUtc = i.CreatedAtUtc,
        CompletedAtUtc = i.CompletedAtUtc,
    };
}
