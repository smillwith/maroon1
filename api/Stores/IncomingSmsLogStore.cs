using Dapper;
using Maroon1.Api.Data;
using Maroon1.Api.Models;

namespace Maroon1.Api.Stores;

public sealed class IncomingSmsLogStore : DataStore, IIncomingSmsLogStore
{
    private const string InsertSql = """
        INSERT INTO dbo.IncomingSmsLogs
            (MessageSid, AccountSid, [From], [To], Body, NumMedia, RawFormJson, ReceivedAtUtc)
        OUTPUT INSERTED.Id
        VALUES
            (@MessageSid, @AccountSid, @From, @To, @Body, @NumMedia, @RawFormJson, @ReceivedAtUtc);
        """;

    public IncomingSmsLogStore(ISqlConnectionFactory connectionFactory)
        : base(connectionFactory)
    {
    }

    public Task<long> InsertAsync(IncomingSmsLog log, CancellationToken cancellationToken = default)
    {
        return WithConnectionAsync(
            async connection =>
            {
                var id = await connection.ExecuteScalarAsync<long>(
                    new CommandDefinition(
                        InsertSql,
                        new
                        {
                            log.MessageSid,
                            log.AccountSid,
                            log.From,
                            log.To,
                            log.Body,
                            log.NumMedia,
                            log.RawFormJson,
                            log.ReceivedAtUtc,
                        },
                        cancellationToken: cancellationToken)).ConfigureAwait(false);
                return id;
            },
            cancellationToken);
    }
}