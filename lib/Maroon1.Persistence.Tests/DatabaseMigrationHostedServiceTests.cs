using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging.Abstractions;

namespace Maroon1.Persistence.Tests;

public class DatabaseMigrationHostedServiceTests
{
    [Fact]
    public async Task StartAsync_skips_when_connection_string_is_not_configured()
    {
        var factory = new UnconfiguredSqlConnectionFactory();
        var migrator = new DatabaseSchemaMigrator(
            factory,
            new EmbeddedSqlScriptProvider(),
            NullLogger<DatabaseSchemaMigrator>.Instance);
        var hosted = new DatabaseMigrationHostedService(
            factory,
            migrator,
            NullLogger<DatabaseMigrationHostedService>.Instance);

        await hosted.StartAsync(CancellationToken.None);
    }

    private sealed class UnconfiguredSqlConnectionFactory : ISqlConnectionFactory
    {
        public bool IsConfigured => false;

        public SqlConnection CreateConnection() =>
            throw new InvalidOperationException("Connection should not be created when unconfigured.");
    }
}
