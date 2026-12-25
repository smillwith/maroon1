using System.Text.Json;
using Maroon1.Functions.Chat;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Maroon1.Functions;

public sealed class ChatAgentTurnFunction(AgentChatService agentChat, ILogger<ChatAgentTurnFunction> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
    };

    [Function("ChatProcessAgentTurn")]
    public async Task ProcessTurn(
        [QueueTrigger(ChatAgentTurnQueues.DefaultQueueName, Connection = "AzureWebJobsStorage")] string rawMessage,
        CancellationToken cancellationToken)
    {
        ChatAgentTurnQueueMessage? message;
        try
        {
            message = JsonSerializer.Deserialize<ChatAgentTurnQueueMessage>(rawMessage, JsonOptions);
        }
        catch (JsonException ex)
        {
            logger.LogError(ex, "Chat agent turn queue message was not valid JSON.");
            return;
        }

        if (message is null || message.AgentRequestLogId == Guid.Empty)
        {
            logger.LogWarning("Chat agent turn queue message was empty or missing AgentRequestLogId.");
            return;
        }

        logger.LogInformation(
            "Processing chat agent turn. AgentRequestLogId={AgentRequestLogId} SubscriberId={SubscriberId} CorrelationId={CorrelationId}",
            message.AgentRequestLogId,
            message.SubscriberId,
            message.CorrelationId);

        var result = await agentChat.ProcessPendingTurnAsync(message.AgentRequestLogId, cancellationToken);
        logger.LogInformation(
            "Chat agent turn finished. AgentRequestLogId={AgentRequestLogId} Status={Status}",
            message.AgentRequestLogId,
            result.Status);
    }
}