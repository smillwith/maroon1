using System.Data;
using Microsoft.Data.SqlClient;

namespace Maroon1.Api.Data;

public sealed class SqlConnectionFactory : ISqlConnectionFactory
{
    private readonly string? _connectionString;

    public SqlConnectionFactory(IConfiguration configuration)
    {
        _connectionString = configuration.GetConnectionString("Maroon1");
    }

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_connectionString);

    public IDbConnection CreateConnection()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Connection string 'Maroon1' is not configured. Set ConnectionStrings:Maroon1.");
        }

        return new SqlConnection(_connectionString);
    }
}