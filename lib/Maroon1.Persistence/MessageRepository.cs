using Dapper;
using Microsoft.Data.SqlClient;

namespace Maroon1.Persistence;

public sealed class MessageRepository(ISqlConnectionFactory connectionFactory) : IMessageRepository
{
    private const string SelectColumns = """
        Id,
        ConversationId,
        Direction,
        Channel,
        Body,
        TwilioMessageSid,
        AgentRequestLogId,
        CreatedAt
        """;

    public async Task<Message?> GetByTwilioMessageSidAsync(
        string twilioMessageSid,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            $"""
            SELECT {SelectColumns}
            FROM dbo.Messages
            WHERE TwilioMessageSid = @TwilioMessageSid;
            """,
            new { TwilioMessageSid = twilioMessageSid },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Message>(command);
    }

    public async Task<bool> ExistsByTwilioMessageSidAsync(
        string twilioMessageSid,
        CancellationToken cancellationToken = default)
    {
        var existing = await GetByTwilioMessageSidAsync(twilioMessageSid, cancellationToken);
        return existing is not null;
    }

    public async Task<Guid> InsertAsync(Message message, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            """
            INSERT INTO dbo.Messages (
                ConversationId,
                Direction,
                Channel,
                Body,
                TwilioMessageSid,
                AgentRequestLogId,
                CreatedAt)
            OUTPUT INSERTED.Id
            VALUES (
                @ConversationId,
                @Direction,
                @Channel,
                @Body,
                @TwilioMessageSid,
                @AgentRequestLogId,
                @CreatedAt);
            """,
            new
            {
                message.ConversationId,
                message.Direction,
                message.Channel,
                message.Body,
                message.TwilioMessageSid,
                message.AgentRequestLogId,
                CreatedAt = message.CreatedAt == default ? DateTime.UtcNow : message.CreatedAt,
            },
            cancellationToken: cancellationToken);

        try
        {
            return await connection.ExecuteScalarAsync<Guid>(command);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627 && message.TwilioMessageSid is not null)
        {
            var existing = await GetByTwilioMessageSidAsync(message.TwilioMessageSid, cancellationToken)
                ?? throw new InvalidOperationException(
                    $"Message unique conflict for Twilio SID {message.TwilioMessageSid} but no row was found.",
                    ex);
            return existing.Id;
        }
    }

    public async Task<IReadOnlyList<Message>> ListRecentByConversationAsync(
        Guid conversationId,
        int take,
        CancellationToken cancellationToken = default)
    {
        if (take < 1)
        {
            return [];
        }

        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            $"""
            SELECT TOP (@Take) {SelectColumns}
            FROM dbo.Messages
            WHERE ConversationId = @ConversationId
            ORDER BY CreatedAt DESC;
            """,
            new { ConversationId = conversationId, Take = take },
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<Message>(command);
        return rows.AsList();
    }
}
