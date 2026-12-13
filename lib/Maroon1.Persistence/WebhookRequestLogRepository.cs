using Dapper;

namespace Maroon1.Persistence;

public sealed class WebhookRequestLogRepository(ISqlConnectionFactory connectionFactory) : IWebhookRequestLogRepository
{
    private const string InsertSql = """
        INSERT INTO dbo.WebhookRequestLogs (
            ReceivedAtUtc,
            HttpMethod,
            RequestPath,
            QueryString,
            ContentType,
            Body,
            ClientIp,
            UserAgent,
            HeadersJson,
            CorrelationId)
        OUTPUT INSERTED.Id
        VALUES (
            @ReceivedAtUtc,
            @HttpMethod,
            @RequestPath,
            @QueryString,
            @ContentType,
            @Body,
            @ClientIp,
            @UserAgent,
            @HeadersJson,
            @CorrelationId);
        """;

    public async Task<Guid> InsertAsync(WebhookRequestLogInsert log, CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        var command = new CommandDefinition(
            InsertSql,
            new
            {
                ReceivedAtUtc = log.ReceivedAtUtc.UtcDateTime,
                log.HttpMethod,
                log.RequestPath,
                log.QueryString,
                log.ContentType,
                log.Body,
                log.ClientIp,
                log.UserAgent,
                log.HeadersJson,
                log.CorrelationId,
            },
            cancellationToken: cancellationToken);

        return await connection.ExecuteScalarAsync<Guid>(command);
    }
}