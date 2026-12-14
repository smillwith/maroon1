namespace Maroon1.Functions.Auth;

public sealed class AuthOptions
{
    public const string SectionName = "Auth";

    public string JwtSigningKey { get; set; } = "TBD";

    public string JwtIssuer { get; set; } = "maroon1";

    public string JwtAudience { get; set; } = "maroon1-web";

    public int JwtExpiryMinutes { get; set; } = 60;

    public int MinimumPasswordLength { get; set; } = 8;

    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(JwtSigningKey)
        && !string.Equals(JwtSigningKey, "TBD", StringComparison.OrdinalIgnoreCase)
        && JwtSigningKey.Length >= 32;
}
