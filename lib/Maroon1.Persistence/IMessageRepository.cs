namespace Maroon1.Persistence;

public interface IMessageRepository
{
    Task<Message?> GetByTwilioMessageSidAsync(string twilioMessageSid, CancellationToken cancellationToken = default);

    Task<bool> ExistsByTwilioMessageSidAsync(string twilioMessageSid, CancellationToken cancellationToken = default);

    Task<Guid> InsertAsync(Message message, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Message>> ListRecentByConversationAsync(
        Guid conversationId,
        int take,
        CancellationToken cancellationToken = default);
}
