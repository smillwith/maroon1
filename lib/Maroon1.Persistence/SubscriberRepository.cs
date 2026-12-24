using Dapper;
using Microsoft.Data.SqlClient;

namespace Maroon1.Persistence;

public sealed class SubscriberRepository(ISqlConnectionFactory connectionFactory) : ISubscriberRepository
{
    private const string GetByPhoneSql = """
        SELECT
            Id,
            PhoneNumber,
            PasswordHash,
            DisplayName,
            IsActive,
            CreatedAt,
            LastChatAgentId
        FROM dbo.Subscribers
        WHERE PhoneNumber = @PhoneNumber;
        """;

    private const string InsertSql = """
        INSERT INTO dbo.Subscribers (
            PhoneNumber,
            PasswordHash,
            DisplayName,
            IsActive,
            CreatedAt)
        OUTPUT INSERTED.Id
        VALUES (
            @PhoneNumber,
            @PasswordHash,
            @DisplayName,
            @IsActive,
            @CreatedAt);
        """;

    public async Task<Subscriber?> GetByPhoneAsync(string phoneNumber, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            GetByPhoneSql,
            new { PhoneNumber = phoneNumber },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Subscriber>(command);
    }

    public async Task<Subscriber?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            """
            SELECT
                Id,
                PhoneNumber,
                PasswordHash,
                DisplayName,
                IsActive,
                CreatedAt,
                LastChatAgentId
            FROM dbo.Subscribers
            WHERE Id = @Id;
            """,
            new { Id = id },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<Subscriber>(command);
    }

    public async Task<Guid> InsertAsync(Subscriber subscriber, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            InsertSql,
            new
            {
                subscriber.PhoneNumber,
                subscriber.PasswordHash,
                subscriber.DisplayName,
                subscriber.IsActive,
                CreatedAt = subscriber.CreatedAt == default
                    ? DateTime.UtcNow
                    : subscriber.CreatedAt,
            },
            cancellationToken: cancellationToken);

        try
        {
            return await connection.ExecuteScalarAsync<Guid>(command);
        }
        catch (SqlException ex) when (ex.Number is 2601 or 2627)
        {
            throw new SubscriberPhoneConflictException(subscriber.PhoneNumber, ex);
        }
    }

    public async Task UpdateLastChatAgentIdAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            """
            UPDATE dbo.Subscribers
            SET LastChatAgentId = @ChatAgentId
            WHERE Id = @SubscriberId;
            """,
            new { SubscriberId = subscriberId, ChatAgentId = chatAgentId },
            cancellationToken: cancellationToken);

        await connection.ExecuteAsync(command);
    }
}
