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

    /// <summary>Base64-encoded 32-byte AES key for message obfuscation, or null for legacy accounts.</summary>
    public string? MessageProtectionKey { get; set; }
}
