using System.Text.Json;
using Maroon1.Functions;
using Microsoft.AspNetCore.Http;

namespace Maroon1.Functions.Tests;

public class OpenApiFunctionTests
{
    private const string Spec = """
        {
          "openapi": "3.0.3",
          "servers": [ { "url": "http://localhost:7071", "description": "Local Functions host" } ],
          "paths": {}
        }
        """;

    [Fact]
    public void WithRequestServer_uses_forwarded_staging_origin()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("localhost", 7071);
        context.Request.Headers["X-Forwarded-Proto"] = "https";
        context.Request.Headers["X-Forwarded-Host"] = "func-maroon1-stg-hwgrdqgddxh5f0b9.eastus-01.azurewebsites.net";

        var json = OpenApiFunction.WithRequestServer(Spec, context.Request);
        using var document = JsonDocument.Parse(json);
        var server = document.RootElement.GetProperty("servers")[0];

        Assert.Equal(
            "https://func-maroon1-stg-hwgrdqgddxh5f0b9.eastus-01.azurewebsites.net",
            server.GetProperty("url").GetString());
    }

    [Fact]
    public void WithRequestServer_keeps_local_host_when_not_forwarded()
    {
        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("localhost", 7071);

        var json = OpenApiFunction.WithRequestServer(Spec, context.Request);
        using var document = JsonDocument.Parse(json);

        Assert.Equal(
            "http://localhost:7071",
            document.RootElement.GetProperty("servers")[0].GetProperty("url").GetString());
    }
}
