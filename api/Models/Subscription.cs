namespace Maroon1.Api.Models;

public sealed class Subscription
{
    public Guid Id { get; set; }

    public required string MobileNumber { get; set; }

    public SubscriptionStatus Status { get; set; }

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }
}