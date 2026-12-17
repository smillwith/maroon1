using Maroon1.Persistence;

namespace Maroon1.Functions.Chat;

public sealed class WebChatService(IChatStore chatStore, IChatWorkItemRepository workItems)
{
    public async Task<ChatMessagesResponse> ListAsync(Guid subscriberId, CancellationToken cancellationToken)
    {
        var messages = await chatStore.ListRecentMessagesAsync(
            subscriberId,
            IChatStore.DefaultRecentMessageTake,
            cancellationToken);
        var pending = await workItems.ListPendingBySubscriberAsync(subscriberId, cancellationToken);
        return Map(messages, pending, agentStatus: pending.Count > 0 ? pending[0].Status : null);
    }

    public async Task<ChatMessagesResponse> EnqueueSendAsync(
        Guid subscriberId,
        string text,
        Guid correlationId,
        CancellationToken cancellationToken)
    {
        var appended = await chatStore.TryAppendAcceptedMessageAsync(
            new AcceptedMessageInsert(
                subscriberId,
                MessageDirection.Inbound,
                MessageChannel.Web,
                text),
            cancellationToken)
            ?? throw new InvalidOperationException("Accepted inbound message was not persisted.");

        await workItems.EnqueueAsync(
            new ChatWorkItemEnqueue(
                subscriberId,
                appended.Message.Id,
                MessageChannel.Web,
                text,
                correlationId),
            cancellationToken);

        return await ListAsync(subscriberId, cancellationToken);
    }

    public static ChatMessagesResponse Map(
        IReadOnlyList<Message> messages,
        IReadOnlyList<ChatWorkItem> pending,
        string? agentStatus)
    {
        return new ChatMessagesResponse
        {
            Messages = ChatFunction.Map(messages),
            AgentStatus = agentStatus,
            Pending = pending.Select(p => new ChatPendingWorkDto
            {
                Id = p.Id,
                Status = p.Status,
                CreatedAt = p.CreatedAtUtc,
            }).ToList(),
        };
    }
}
