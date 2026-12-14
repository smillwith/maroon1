using System.Diagnostics;
using Dapper;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Logging;

namespace Maroon1.Persistence;

public sealed class DatabaseSchemaMigrator(
    ISqlConnectionFactory connectionFactory,
    ISqlScriptProvider scriptProvider,
    ILogger<DatabaseSchemaMigrator> logger)
{
    public const string ApplicationLockName = "Maroon1_SchemaMigrations";
    public const int ApplicationLockTimeoutMs = 30_000;

    public async Task ApplyPendingScriptsAsync(CancellationToken cancellationToken = default)
    {
        await using var connection = connectionFactory.CreateConnection();
        await connection.OpenAsync(cancellationToken);

        await AcquireApplicationLockAsync(connection, cancellationToken);
        try
        {
            var scripts = scriptProvider.GetScripts();
            await EnsureJournalTableAsync(connection, scripts, cancellationToken);

            foreach (var script in scripts)
            {
                cancellationToken.ThrowIfCancellationRequested();

                if (await IsAppliedAsync(connection, script.Name, cancellationToken))
                {
                    logger.LogInformation("Schema script {ScriptName} already applied; skipping.", script.Name);
                    continue;
                }

                logger.LogInformation("Applying schema script {ScriptName}.", script.Name);
                var sw = Stopwatch.StartNew();
                await ApplyScriptAsync(connection, script, cancellationToken);
                sw.Stop();
                logger.LogInformation(
                    "Applied schema script {ScriptName} in {ElapsedMs} ms.",
                    script.Name,
                    sw.ElapsedMilliseconds);
            }
        }
        finally
        {
            await ReleaseApplicationLockAsync(connection);
        }
    }

    private async Task EnsureJournalTableAsync(
        SqlConnection connection,
        IReadOnlyList<SqlScript> scripts,
        CancellationToken cancellationToken)
    {
        var exists = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                "SELECT CASE WHEN OBJECT_ID(N'dbo.SchemaScripts', N'U') IS NULL THEN 0 ELSE 1 END",
                cancellationToken: cancellationToken));

        if (exists == 1)
        {
            return;
        }

        var bootstrap = scripts.FirstOrDefault(s =>
            string.Equals(s.Name, "000_create_schema_scripts.sql", StringComparison.OrdinalIgnoreCase));

        if (bootstrap is null)
        {
            throw new InvalidOperationException(
                "Embedded script '000_create_schema_scripts.sql' is required to create dbo.SchemaScripts.");
        }

        logger.LogInformation("Creating dbo.SchemaScripts from {ScriptName}.", bootstrap.Name);
        await ExecuteBatchesAsync(connection, bootstrap.Body, transaction: null, cancellationToken);
    }

    private static async Task ApplyScriptAsync(
        SqlConnection connection,
        SqlScript script,
        CancellationToken cancellationToken)
    {
        await using var transaction = (SqlTransaction)await connection.BeginTransactionAsync(cancellationToken);
        try
        {
            await ExecuteBatchesAsync(connection, script.Body, transaction, cancellationToken);
            await connection.ExecuteAsync(
                new CommandDefinition(
                    """
                    INSERT INTO dbo.SchemaScripts (Name)
                    VALUES (@Name)
                    """,
                    new { script.Name },
                    transaction,
                    cancellationToken: cancellationToken));
            await transaction.CommitAsync(cancellationToken);
        }
        catch
        {
            await transaction.RollbackAsync(CancellationToken.None);
            throw;
        }
    }

    private static async Task ExecuteBatchesAsync(
        SqlConnection connection,
        string scriptBody,
        SqlTransaction? transaction,
        CancellationToken cancellationToken)
    {
        foreach (var batch in SqlScriptBatchSplitter.Split(scriptBody))
        {
            await connection.ExecuteAsync(
                new CommandDefinition(
                    batch,
                    transaction: transaction,
                    cancellationToken: cancellationToken));
        }
    }

    private static async Task<bool> IsAppliedAsync(
        SqlConnection connection,
        string name,
        CancellationToken cancellationToken)
    {
        var applied = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                """
                SELECT CASE WHEN EXISTS (
                    SELECT 1 FROM dbo.SchemaScripts WHERE Name = @Name
                ) THEN 1 ELSE 0 END
                """,
                new { Name = name },
                cancellationToken: cancellationToken));

        return applied == 1;
    }

    private async Task AcquireApplicationLockAsync(SqlConnection connection, CancellationToken cancellationToken)
    {
        var result = await connection.ExecuteScalarAsync<int>(
            new CommandDefinition(
                """
                DECLARE @result int;
                EXEC @result = sp_getapplock
                    @Resource = @Resource,
                    @LockMode = N'Exclusive',
                    @LockOwner = N'Session',
                    @LockTimeout = @LockTimeout;
                SELECT @result;
                """,
                new { Resource = ApplicationLockName, LockTimeout = ApplicationLockTimeoutMs },
                cancellationToken: cancellationToken));

        if (result < 0)
        {
            logger.LogError(
                "Timed out or failed acquiring schema migration lock {LockName} (sp_getapplock result {LockResult}).",
                ApplicationLockName,
                result);
            throw new InvalidOperationException(
                $"Could not acquire exclusive application lock '{ApplicationLockName}' (sp_getapplock result {result}).");
        }
    }

    private static Task ReleaseApplicationLockAsync(SqlConnection connection) =>
        connection.ExecuteAsync(
            """
            EXEC sp_releaseapplock
                @Resource = @Resource,
                @LockOwner = N'Session';
            """,
            new { Resource = ApplicationLockName });
}
