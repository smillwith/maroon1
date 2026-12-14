using Dapper;
using Microsoft.Data.SqlClient;

namespace Maroon1.Persistence;

public sealed class ConversationRepository(ISqlConnectionFactory connectionFactory) : IConversationRepository
{
    private const string SelectColumns = """
        Id,
        SubscriberId,
        StartedAt,
        LastMessageAt,
        FoundryConversationId,
        FoundryLastResponseId
        """;

    public async Task<Conversation?> GetBySubscriberIdAsync(
        Guid subscriberId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            $"""
            SELECT {SelectColumns}
            FROM dbo.Conversations
            WHERE SubscriberId = @SubscriberId;
            """,
            new { SubscriberId = subscriberId },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Conversation>(command);
    }

    public async Task<Conversation?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            $"""
            SELECT {SelectColumns}
            FROM dbo.Conversations
            WHERE Id = @Id;
            """,
            new { Id = id },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Conversation>(command);
    }

    public async Task<Guid> InsertAsync(Conversation conversation, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var startedAt = conversation.StartedAt == default ? DateTime.UtcNow : conversation.StartedAt;
        var lastMessageAt = conversation.LastMessageAt == default ? startedAt : conversation.LastMessageAt;

        var command = new CommandDefinition(
            """
            INSERT INTO dbo.Conversations (
                SubscriberId,
                StartedAt,
                LastMessageAt,
                FoundryConversationId,
                FoundryLastResponseId)
            OUTPUT INSERTED.Id
            VALUES (
                @SubscriberId,
                @StartedAt,
                @LastMessageAt,
                @FoundryConversationId,
                @FoundryLastResponseId);
            """,
            new
            {
                conversation.SubscriberId,
                StartedAt = startedAt,
                LastMessageAt = lastMessageAt,
                conversation.FoundryConversationId,
                conversation.FoundryLastResponseId,
            },
            cancellationToken: cancellationToken);

        try
        {
            return await connection.ExecuteScalarAsync<Guid>(command);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            var existing = await GetBySubscriberIdAsync(conversation.SubscriberId, cancellationToken)
                ?? throw new InvalidOperationException(
                    $"Conversation unique conflict for subscriber {conversation.SubscriberId} but no row was found.",
                    ex);
            return existing.Id;
        }
    }

    public async Task UpdateActivityAsync(
        Guid conversationId,
        DateTime lastMessageAt,
        string? foundryConversationId = null,
        string? foundryLastResponseId = null,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            """
            UPDATE dbo.Conversations
            SET LastMessageAt = @LastMessageAt,
                FoundryConversationId = COALESCE(@FoundryConversationId, FoundryConversationId),
                FoundryLastResponseId = COALESCE(@FoundryLastResponseId, FoundryLastResponseId)
            WHERE Id = @Id;
            """,
            new
            {
                Id = conversationId,
                LastMessageAt = lastMessageAt,
                FoundryConversationId = foundryConversationId,
                FoundryLastResponseId = foundryLastResponseId,
            },
            cancellationToken: cancellationToken);

        await connection.ExecuteAsync(command);
    }
}
