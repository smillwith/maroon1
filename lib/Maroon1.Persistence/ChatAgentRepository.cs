using Dapper;

namespace Maroon1.Persistence;

public sealed class ChatAgentRepository(ISqlConnectionFactory connectionFactory) : IChatAgentRepository
{
    private const string SelectColumns = """
        Id,
        DisplayName,
        Description,
        FoundryAgentName,
        AvatarFileName,
        IsActive,
        SortOrder,
        CreatedAtUtc
        """;

    public async Task<IReadOnlyList<ChatAgent>> ListActiveAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            $"""
            SELECT {SelectColumns}
            FROM dbo.ChatAgents
            WHERE IsActive = 1
            ORDER BY SortOrder, DisplayName;
            """,
            cancellationToken: cancellationToken);

        var rows = await connection.QueryAsync<ChatAgent>(command);
        return rows.ToList();
    }

    public async Task<ChatAgent?> GetByIdAsync(string id, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            $"""
            SELECT {SelectColumns}
            FROM dbo.ChatAgents
            WHERE Id = @Id;
            """,
            new { Id = id },
            cancellationToken: cancellationToken);

        return await connection.QuerySingleOrDefaultAsync<ChatAgent>(command);
    }
}