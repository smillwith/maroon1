using System.Data;
using Microsoft.Data.SqlClient;

namespace Maroon1.Api.Data;

public abstract class DataStore
{
    private readonly ISqlConnectionFactory _connectionFactory;

    protected DataStore(ISqlConnectionFactory connectionFactory)
    {
        _connectionFactory = connectionFactory;
    }

    protected async Task<T> WithConnectionAsync<T>(
        Func<IDbConnection, Task<T>> action,
        CancellationToken cancellationToken = default)
    {
        await using var connection = (SqlConnection)_connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken).ConfigureAwait(false);
        return await action(connection).ConfigureAwait(false);
    }
}