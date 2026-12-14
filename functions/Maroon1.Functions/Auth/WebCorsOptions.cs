namespace Maroon1.Functions.Auth;

public sealed class WebCorsOptions
{
    public const string SectionName = "Web";

    /// <summary>Comma-separated extra origins (staging SPA URL). Local Vite/Start origins are always allowed.</summary>
    public string Origin { get; set; } = "";

    public string[] ResolveOrigins()
    {
        var origins = new List<string>
        {
            "http://localhost:3000",
            "http://localhost:5173",
            "http://127.0.0.1:3000",
            "http://127.0.0.1:5173",
        };

        foreach (var part in Origin.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            if (!origins.Contains(part, StringComparer.OrdinalIgnoreCase))
            {
                origins.Add(part);
            }
        }

        return [.. origins];
    }

    public bool IsAllowedOrigin(string? origin) =>
        !string.IsNullOrWhiteSpace(origin)
        && ResolveOrigins().Contains(origin, StringComparer.OrdinalIgnoreCase);
}
