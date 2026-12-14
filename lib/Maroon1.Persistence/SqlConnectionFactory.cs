using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

namespace Maroon1.Persistence;

public sealed class SqlConnectionFactory(IConfiguration configuration) : ISqlConnectionFactory
{
    private readonly string? _connectionString = configuration.GetConnectionString("Maroon1");

    public bool IsConfigured => !string.IsNullOrWhiteSpace(_connectionString);

    public SqlConnection CreateConnection()
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException("Connection string 'Maroon1' is not configured.");
        }

        return new SqlConnection(_connectionString);
    }
}