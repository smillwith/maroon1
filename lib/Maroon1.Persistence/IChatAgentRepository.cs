namespace Maroon1.Persistence;

public interface IChatAgentRepository
{
    Task<IReadOnlyList<ChatAgent>> ListActiveAsync(CancellationToken cancellationToken = default);

    Task<ChatAgent?> GetByIdAsync(string id, CancellationToken cancellationToken = default);
}