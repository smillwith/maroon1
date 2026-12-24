namespace Maroon1.Persistence.Tests;

internal sealed class FakeSubscriberRepository : ISubscriberRepository
{
    public Dictionary<Guid, Subscriber> ById { get; } = new();

    public Dictionary<string, Subscriber> ByPhone { get; } = new();

    public Task<Subscriber?> GetByPhoneAsync(string phoneNumber, CancellationToken cancellationToken = default) =>
        Task.FromResult(ByPhone.TryGetValue(phoneNumber, out var row) ? Clone(row) : null);

    public Task<Subscriber?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Task.FromResult(ById.TryGetValue(id, out var row) ? Clone(row) : null);

    public Task<Guid> InsertAsync(Subscriber subscriber, CancellationToken cancellationToken = default)
    {
        subscriber.Id = subscriber.Id == Guid.Empty ? Guid.NewGuid() : subscriber.Id;
        ById[subscriber.Id] = Clone(subscriber);
        ByPhone[subscriber.PhoneNumber] = ById[subscriber.Id];
        return Task.FromResult(subscriber.Id);
    }

    public Task UpdateLastChatAgentIdAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default)
    {
        if (ById.TryGetValue(subscriberId, out var row))
        {
            row.LastChatAgentId = chatAgentId;
        }

        return Task.CompletedTask;
    }

    public Task<string?> EnsureMessageProtectionKeyAsync(Guid subscriberId, CancellationToken cancellationToken = default)
    {
        if (!ById.TryGetValue(subscriberId, out var row))
        {
            return Task.FromResult<string?>(null);
        }

        if (string.IsNullOrWhiteSpace(row.MessageProtectionKey))
        {
            row.MessageProtectionKey = MessageProtectionKeyGenerator.CreateBase64();
        }

        return Task.FromResult<string?>(row.MessageProtectionKey);
    }

    private static Subscriber Clone(Subscriber s) => new()
    {
        Id = s.Id,
        PhoneNumber = s.PhoneNumber,
        PasswordHash = s.PasswordHash,
        DisplayName = s.DisplayName,
        IsActive = s.IsActive,
        CreatedAt = s.CreatedAt,
        LastChatAgentId = s.LastChatAgentId,
        MessageProtectionKey = s.MessageProtectionKey,
    };
}