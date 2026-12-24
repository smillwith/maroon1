using Dapper;

namespace Maroon1.Persistence;

public sealed class AgentRequestLogRepository(ISqlConnectionFactory connectionFactory) : IAgentRequestLogRepository
{
    private const string SelectColumns = """
        Id,
        SubscriberId,
        ConversationId,
        ChatAgentId,
        Channel,
        CorrelationId,
        Status,
        RequestBody,
        ResponseBody,
        FoundryConversationId,
        FoundryResponseId,
        Error,
        CreatedAt,
        CompletedAt
        """;

    public async Task<Guid> InsertAsync(AgentRequestLogInsert log, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            """
            INSERT INTO dbo.AgentRequestLogs (
                SubscriberId,
                ConversationId,
                ChatAgentId,
                Channel,
                CorrelationId,
                Status,
                RequestBody,
                ResponseBody,
                FoundryConversationId,
                FoundryResponseId,
                Error,
                CreatedAt,
                CompletedAt)
            OUTPUT INSERTED.Id
            VALUES (
                @SubscriberId,
                @ConversationId,
                @ChatAgentId,
                @Channel,
                @CorrelationId,
                @Status,
                @RequestBody,
                @ResponseBody,
                @FoundryConversationId,
                @FoundryResponseId,
                @Error,
                SYSUTCDATETIME(),
                CASE WHEN @Status = @Pending THEN NULL ELSE SYSUTCDATETIME() END);
            """,
            new
            {
                log.SubscriberId,
                log.ConversationId,
                log.ChatAgentId,
                Channel = log.Channel.ToString(),
                log.CorrelationId,
                log.Status,
                log.RequestBody,
                log.ResponseBody,
                log.FoundryConversationId,
                log.FoundryResponseId,
                log.Error,
                Pending = AgentRequestStatus.Pending,
            },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<Guid>(command);
    }

    public async Task CompleteAsync(AgentRequestLogComplete complete, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            """
            UPDATE dbo.AgentRequestLogs
            SET Status = @Status,
                ResponseBody = @ResponseBody,
                Error = @Error,
                FoundryConversationId = COALESCE(@FoundryConversationId, FoundryConversationId),
                FoundryResponseId = COALESCE(@FoundryResponseId, FoundryResponseId),
                CompletedAt = @CompletedAt
            WHERE Id = @Id;
            """,
            complete,
            cancellationToken: cancellationToken);

        await connection.ExecuteAsync(command);
    }

    public async Task<AgentRequestLog?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            $"""
            SELECT {SelectColumns}
            FROM dbo.AgentRequestLogs
            WHERE Id = @Id;
            """,
            new { Id = id },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<AgentRequestLog>(command);
    }

    public async Task<AgentRequestLog?> GetLatestOpenForSubscriberAgentAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            $"""
            SELECT TOP (1) {SelectColumns}
            FROM dbo.AgentRequestLogs
            WHERE SubscriberId = @SubscriberId
              AND ChatAgentId = @ChatAgentId
              AND CompletedAt IS NULL
            ORDER BY CreatedAt DESC;
            """,
            new { SubscriberId = subscriberId, ChatAgentId = chatAgentId },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<AgentRequestLog>(command);
    }
}
