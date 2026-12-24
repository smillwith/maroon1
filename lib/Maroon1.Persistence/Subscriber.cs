namespace Maroon1.Persistence;

public sealed class Subscriber
{
    public Guid Id { get; set; }

    public string PhoneNumber { get; set; } = "";

    public string PasswordHash { get; set; } = "";

    public string? DisplayName { get; set; }

    public bool IsActive { get; set; }

    public DateTime CreatedAt { get; set; }

    public string? LastChatAgentId { get; set; }
}
