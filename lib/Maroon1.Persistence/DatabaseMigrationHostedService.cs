using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace Maroon1.Persistence;

public sealed class DatabaseMigrationHostedService(
    ISqlConnectionFactory connectionFactory,
    DatabaseSchemaMigrator migrator,
    ILogger<DatabaseMigrationHostedService> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!connectionFactory.IsConfigured)
        {
            logger.LogDebug("Skipping schema scripts; ConnectionStrings:Maroon1 is not configured.");
            return;
        }

        await migrator.ApplyPendingScriptsAsync(cancellationToken);
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
