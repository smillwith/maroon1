namespace Maroon1.Persistence;

public interface IAgentRequestLogRepository
{
    Task<Guid> InsertAsync(AgentRequestLogInsert log, CancellationToken cancellationToken = default);

    Task CompleteAsync(AgentRequestLogComplete complete, CancellationToken cancellationToken = default);

    Task<AgentRequestLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<AgentRequestLog?> GetLatestOpenForSubscriberAgentAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default);
}
