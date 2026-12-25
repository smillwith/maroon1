using System.Text.Json;
using Azure.Core;
using Azure.Identity;
using Azure.Storage.Queues;
using Azure.Storage.Queues.Models;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maroon1.Functions.Chat;

public sealed class StorageChatAgentTurnQueue(
    IConfiguration configuration,
    IOptions<ChatOptions> chatOptions,
    ILogger<StorageChatAgentTurnQueue> logger) : IChatAgentTurnQueue
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
    };

    private QueueClient? _client;

    private static readonly QueueClientOptions QueueClientOptions = new()
    {
        MessageEncoding = QueueMessageEncoding.Base64,
    };

    public async Task EnqueueAsync(ChatAgentTurnQueueMessage message, CancellationToken cancellationToken = default)
    {
        var client = await GetClientAsync(cancellationToken);
        var json = JsonSerializer.Serialize(message, JsonOptions);
        await client.SendMessageAsync(json, cancellationToken);
    }

    private async Task<QueueClient> GetClientAsync(CancellationToken cancellationToken)
    {
        if (_client is not null)
        {
            return _client;
        }

        var queueName = string.IsNullOrWhiteSpace(chatOptions.Value.AgentTurnQueueName)
            ? ChatAgentTurnQueues.DefaultQueueName
            : chatOptions.Value.AgentTurnQueueName.Trim();

        var serviceUri = configuration["AzureWebJobsStorage:queueServiceUri"]
            ?? configuration["AzureWebJobsStorage__queueServiceUri"];
        if (!string.IsNullOrWhiteSpace(serviceUri))
        {
            var credential = ResolveQueueCredential();
            var queueService = new QueueServiceClient(new Uri(serviceUri.TrimEnd('/')), credential, QueueClientOptions);
            var client = queueService.GetQueueClient(queueName);
            await client.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
            _client = client;
            return _client;
        }

        var connectionString = configuration.GetConnectionString("AzureWebJobsStorage")
            ?? configuration["AzureWebJobsStorage"];
        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException(
                "Set AzureWebJobsStorage (connection string) or AzureWebJobsStorage__queueServiceUri for chat agent turns.");
        }

        var legacyClient = new QueueClient(connectionString, queueName, QueueClientOptions);
        await legacyClient.CreateIfNotExistsAsync(cancellationToken: cancellationToken);
        _client = legacyClient;
        logger.LogDebug("Chat agent turn queue {QueueName} uses connection string binding.", queueName);
        return _client;
    }

    private TokenCredential ResolveQueueCredential()
    {
        var clientId = configuration["AzureWebJobsStorage:clientId"]
            ?? configuration["AzureWebJobsStorage__clientId"]
            ?? configuration["AZURE_CLIENT_ID"];
        if (!string.IsNullOrWhiteSpace(clientId))
        {
            logger.LogDebug("Chat agent turn queue using managed identity client id {ClientId}.", clientId.Trim());
            return new ManagedIdentityCredential(ManagedIdentityId.FromUserAssignedClientId(clientId.Trim()));
        }

        return new DefaultAzureCredential();
    }
}