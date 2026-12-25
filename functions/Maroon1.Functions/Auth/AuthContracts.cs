namespace Maroon1.Functions.Auth;

public sealed class AuthCredentialsRequest
{
    public string? PhoneNumber { get; set; }

    public string? Password { get; set; }
}

public sealed class AuthTokenResponse
{
    public Guid SubscriberId { get; set; }

    public string Token { get; set; } = "";

    public string? LastChatAgentId { get; set; }

    /// <summary>Base64 AES key for decrypting chat message bodies client-side.</summary>
    public string? MessageProtectionKey { get; set; }
}

public sealed class AuthMessageKeyResponse
{
    public string MessageProtectionKey { get; set; } = "";
}

public sealed class AuthErrorResponse
{
    public string Error { get; set; } = "";

    public string Message { get; set; } = "";
}
