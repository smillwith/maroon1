using Maroon1.Persistence;
using Microsoft.Extensions.Logging;

namespace Maroon1.Functions.Chat;

public sealed class ChatWorkProcessor(
    IChatWorkItemRepository workItems,
    AgentChatService agentChat,
    ILogger<ChatWorkProcessor> logger)
{
    public const int DefaultBatchSize = 5;
    public const int LeaseSeconds = 600;

    public async Task<int> ProcessBatchAsync(
        int maxItems = DefaultBatchSize,
        CancellationToken cancellationToken = default)
    {
        var processed = 0;
        for (var i = 0; i < maxItems; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var item = await workItems.DequeueAsync(LeaseSeconds, cancellationToken);
            if (item is null)
            {
                break;
            }

            try
            {
                var channel = Enum.TryParse<MessageChannel>(item.Channel, ignoreCase: true, out var parsed)
                    ? parsed
                    : MessageChannel.Web;
                var turn = await agentChat.GenerateAcceptedReplyAsync(
                    item.SubscriberId,
                    item.Body,
                    channel,
                    item.CorrelationId,
                    cancellationToken);
                await workItems.CompleteAsync(item.Id, turn.AgentRequestLogId, cancellationToken);
                processed++;
                logger.LogInformation(
                    "Chat work item completed. Id={WorkItemId} Status={AgentStatus} CorrelationId={CorrelationId}",
                    item.Id,
                    turn.Status,
                    item.CorrelationId);
            }
            catch (Exception ex)
            {
                logger.LogError(
                    ex,
                    "Chat work item failed. Id={WorkItemId} CorrelationId={CorrelationId}",
                    item.Id,
                    item.CorrelationId);
                await workItems.FailAsync(item.Id, ex.Message, agentRequestLogId: null, cancellationToken);
                processed++;
            }
        }

        return processed;
    }
}
