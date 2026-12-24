namespace Maroon1.Persistence;

public interface IChatStore
{
    const int DefaultRecentMessageTake = 20;

    Task<Guid> LogAgentAttemptAsync(AgentRequestLogInsert log, CancellationToken cancellationToken = default);

    Task CompleteAgentAttemptAsync(AgentRequestLogComplete complete, CancellationToken cancellationToken = default);

    Task<Conversation?> GetActiveConversationAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default);

    Task<AppendAcceptedMessageResult?> TryAppendAcceptedMessageAsync(
        AcceptedMessageInsert message,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Message>> ListRecentMessagesAsync(
        Guid subscriberId,
        string chatAgentId,
        int take = DefaultRecentMessageTake,
        CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Message>> ListRecentMessagesByConversationAsync(
        Guid conversationId,
        int take = DefaultRecentMessageTake,
        CancellationToken cancellationToken = default);
}

public sealed record AppendAcceptedMessageResult(
    Conversation Conversation,
    Message Message,
    bool CreatedConversation,
    bool AlreadyExisted);
