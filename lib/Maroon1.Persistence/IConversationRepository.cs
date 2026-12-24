namespace Maroon1.Persistence;

public interface IConversationRepository
{
    Task<Conversation?> GetBySubscriberAndChatAgentIdAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default);

    Task<Conversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<Guid> InsertAsync(Conversation conversation, CancellationToken cancellationToken = default);

    Task UpdateActivityAsync(
        Guid conversationId,
        DateTime lastMessageAt,
        string? foundryConversationId = null,
        string? foundryLastResponseId = null,
        CancellationToken cancellationToken = default);
}
