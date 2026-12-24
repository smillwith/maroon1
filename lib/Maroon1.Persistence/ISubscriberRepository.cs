namespace Maroon1.Persistence;

public interface ISubscriberRepository
{
    Task<Subscriber?> GetByPhoneAsync(string phoneNumber, CancellationToken cancellationToken = default);

    Task<Subscriber?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Guid> InsertAsync(Subscriber subscriber, CancellationToken cancellationToken = default);

    Task UpdateLastChatAgentIdAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default);

    Task<string?> EnsureMessageProtectionKeyAsync(Guid subscriberId, CancellationToken cancellationToken = default);
}
