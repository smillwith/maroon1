using Dapper;

namespace Maroon1.Persistence;

public sealed class ChatWorkItemRepository(ISqlConnectionFactory connectionFactory) : IChatWorkItemRepository
{
    public async Task<ChatWorkItem> EnqueueAsync(
        ChatWorkItemEnqueue item,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            "dbo.ChatWorkItems_Enqueue",
            new
            {
                item.SubscriberId,
                item.InboundMessageId,
                Channel = item.Channel.ToString(),
                item.Body,
                item.CorrelationId,
            },
            commandType: System.Data.CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        return await connection.QuerySingleAsync<ChatWorkItem>(command);
    }

    public async Task<ChatWorkItem?> DequeueAsync(
        int leaseSeconds = 600,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            "dbo.ChatWorkItems_Dequeue",
            new { LeaseSeconds = leaseSeconds },
            commandType: System.Data.CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<ChatWorkItem>(command);
    }

    public async Task CompleteAsync(
        Guid id,
        Guid? agentRequestLogId = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            "dbo.ChatWorkItems_Complete",
            new { Id = id, AgentRequestLogId = agentRequestLogId },
            commandType: System.Data.CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        await connection.ExecuteAsync(command);
    }

    public async Task FailAsync(
        Guid id,
        string? lastError,
        Guid? agentRequestLogId = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            "dbo.ChatWorkItems_Fail",
            new
            {
                Id = id,
                LastError = TruncateError(lastError),
                AgentRequestLogId = agentRequestLogId,
            },
            commandType: System.Data.CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        await connection.ExecuteAsync(command);
    }

    public async Task<IReadOnlyList<ChatWorkItem>> ListPendingBySubscriberAsync(
        Guid subscriberId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            "dbo.ChatWorkItems_ListPendingBySubscriber",
            new { SubscriberId = subscriberId },
            commandType: System.Data.CommandType.StoredProcedure,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<ChatWorkItem>(command);
        return rows.AsList();
    }

    private static string? TruncateError(string? lastError)
    {
        if (string.IsNullOrEmpty(lastError) || lastError.Length <= 2000)
        {
            return lastError;
        }

        return lastError[..2000];
    }
}
