using Maroon1.Functions.Auth;
using Microsoft.AspNetCore.Http;

namespace Maroon1.Functions.Tests;

public class WebCorsOptionsTests
{
    [Fact]
    public void Allows_local_vite_origins_and_configured_extras()
    {
        var options = new WebCorsOptions { Origin = "https://app.example.com" };

        Assert.True(options.IsAllowedOrigin("http://localhost:3000"));
        Assert.True(options.IsAllowedOrigin("https://app.example.com"));
        Assert.False(options.IsAllowedOrigin("https://evil.example"));
        Assert.False(options.IsAllowedOrigin(null));
    }

    [Fact]
    public void Apply_writes_preflight_headers()
    {
        var headers = new HeaderDictionary();
        WebCorsHeaders.Apply(headers, "http://localhost:3000");

        Assert.Equal("http://localhost:3000", headers["Access-Control-Allow-Origin"]);
        Assert.Contains("Authorization", headers["Access-Control-Allow-Headers"].ToString(), StringComparison.Ordinal);
        Assert.Contains("OPTIONS", headers["Access-Control-Allow-Methods"].ToString(), StringComparison.Ordinal);
    }
}
