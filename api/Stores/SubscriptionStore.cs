using Dapper;
using Maroon1.Api.Data;
using Maroon1.Api.Models;

namespace Maroon1.Api.Stores;

public sealed class SubscriptionStore : DataStore
{
    private const string GetByMobileSql = """
        SELECT Id, MobileNumber, Status, CreatedAtUtc, UpdatedAtUtc
        FROM dbo.Subscriptions
        WHERE MobileNumber = @MobileNumber;
        """;

    private const string InsertSql = """
        INSERT INTO dbo.Subscriptions (Id, MobileNumber, Status, CreatedAtUtc, UpdatedAtUtc)
        VALUES (@Id, @MobileNumber, @Status, @CreatedAtUtc, @UpdatedAtUtc);
        """;

    public SubscriptionStore(ISqlConnectionFactory connectionFactory)
        : base(connectionFactory)
    {
    }

    public Task<Subscription?> GetByMobileNumberAsync(
        string mobileNumber,
        CancellationToken cancellationToken = default)
    {
        return WithConnectionAsync(
            async connection =>
            {
                var row = await connection.QuerySingleOrDefaultAsync<SubscriptionRow>(
                    new CommandDefinition(
                        GetByMobileSql,
                        new { MobileNumber = mobileNumber },
                        cancellationToken: cancellationToken)).ConfigureAwait(false);
                return row?.ToModel();
            },
            cancellationToken);
    }

    public Task InsertAsync(Subscription subscription, CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
        if (subscription.Id == Guid.Empty)
        {
            subscription.Id = Guid.NewGuid();
        }

        if (subscription.CreatedAtUtc == default)
        {
            subscription.CreatedAtUtc = now;
        }

        subscription.UpdatedAtUtc = now;

        return WithConnectionAsync(
            async connection =>
            {
                await connection.ExecuteAsync(
                    new CommandDefinition(
                        InsertSql,
                        new
                        {
                            subscription.Id,
                            subscription.MobileNumber,
                            Status = (byte)subscription.Status,
                            subscription.CreatedAtUtc,
                            subscription.UpdatedAtUtc,
                        },
                        cancellationToken: cancellationToken)).ConfigureAwait(false);
                return 0;
            },
            cancellationToken);
    }

    private sealed class SubscriptionRow
    {
        public Guid Id { get; init; }

        public string MobileNumber { get; init; } = "";

        public byte Status { get; init; }

        public DateTime CreatedAtUtc { get; init; }

        public DateTime UpdatedAtUtc { get; init; }

        public Subscription ToModel() => new()
        {
            Id = Id,
            MobileNumber = MobileNumber,
            Status = (SubscriptionStatus)Status,
            CreatedAtUtc = CreatedAtUtc,
            UpdatedAtUtc = UpdatedAtUtc,
        };
    }
}