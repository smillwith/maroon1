namespace Maroon1.Persistence;

public interface IChatWorkItemRepository
{
    Task<ChatWorkItem> EnqueueAsync(ChatWorkItemEnqueue item, CancellationToken cancellationToken = default);

    Task<ChatWorkItem?> DequeueAsync(int leaseSeconds = 600, CancellationToken cancellationToken = default);

    Task CompleteAsync(Guid id, Guid? agentRequestLogId = null, CancellationToken cancellationToken = default);

    Task FailAsync(
        Guid id,
        string? lastError,
        Guid? agentRequestLogId = null,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ChatWorkItem>> ListPendingBySubscriberAsync(
        Guid subscriberId,
        CancellationToken cancellationToken = default);
}
