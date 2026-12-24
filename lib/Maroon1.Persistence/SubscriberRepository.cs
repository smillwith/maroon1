using System.Security.Cryptography;
using Dapper;
using Microsoft.Data.SqlClient;

namespace Maroon1.Persistence;

public sealed class SubscriberRepository(ISqlConnectionFactory connectionFactory) : ISubscriberRepository
{
    private const string SubscriberColumns = """
        Id,
        PhoneNumber,
        PasswordHash,
        DisplayName,
        IsActive,
        CreatedAt,
        LastChatAgentId,
        MessageProtectionKey
        """;

    private const string GetByPhoneSql = $"""
        SELECT {SubscriberColumns}
        FROM dbo.Subscribers
        WHERE PhoneNumber = @PhoneNumber;
        """;

    private const string InsertSql = """
        INSERT INTO dbo.Subscribers (
            PhoneNumber,
            PasswordHash,
            DisplayName,
            IsActive,
            CreatedAt,
            MessageProtectionKey)
        OUTPUT INSERTED.Id
        VALUES (
            @PhoneNumber,
            @PasswordHash,
            @DisplayName,
            @IsActive,
            @CreatedAt,
            @MessageProtectionKey);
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
            $"""
            SELECT {SubscriberColumns}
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
                subscriber.MessageProtectionKey,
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

    public async Task<string?> EnsureMessageProtectionKeyAsync(
        Guid subscriberId,
        CancellationToken cancellationToken = default)
    {
        var existing = await GetByIdAsync(subscriberId, cancellationToken);
        if (existing is null)
        {
            return null;
        }

        if (!string.IsNullOrWhiteSpace(existing.MessageProtectionKey))
        {
            return existing.MessageProtectionKey;
        }

        var key = MessageProtectionKeyGenerator.CreateBase64();
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            """
            UPDATE dbo.Subscribers
            SET MessageProtectionKey = @MessageProtectionKey
            WHERE Id = @SubscriberId
              AND MessageProtectionKey IS NULL;
            """,
            new { SubscriberId = subscriberId, MessageProtectionKey = key },
            cancellationToken: cancellationToken);

        await connection.ExecuteAsync(command);
        var refreshed = await GetByIdAsync(subscriberId, cancellationToken);
        return refreshed?.MessageProtectionKey ?? key;
    }
}

public static class MessageProtectionKeyGenerator
{
    public const int KeyLengthBytes = 32;

    public static string CreateBase64()
    {
        var bytes = RandomNumberGenerator.GetBytes(KeyLengthBytes);
        return Convert.ToBase64String(bytes);
    }

    public static byte[]? TryParseBase64(string? base64)
    {
        if (string.IsNullOrWhiteSpace(base64))
        {
            return null;
        }

        try
        {
            var bytes = Convert.FromBase64String(base64);
            return bytes.Length == KeyLengthBytes ? bytes : null;
        }
        catch (FormatException)
        {
            return null;
        }
    }
}
