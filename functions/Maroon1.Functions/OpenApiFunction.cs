using System.Text.Json;
using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Maroon1.Functions;

public class OpenApiFunction
{
    [Function("OpenApiDocument")]
    public IActionResult Document(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "swagger.json")] HttpRequest req)
    {
        var path = Path.Combine(AppContext.BaseDirectory, "openapi.json");
        if (!File.Exists(path))
        {
            return new NotFoundObjectResult(new { error = "openapi_missing", message = "openapi.json was not copied to the function output." });
        }

        var json = WithRequestServer(File.ReadAllText(path), req);
        return new ContentResult
        {
            Content = json,
            ContentType = "application/json",
            StatusCode = StatusCodes.Status200OK,
        };
    }

    /// <summary>
    /// The checked-in spec lists the local Functions host. Swagger UI uses that server for Try it out,
    /// so rewrite it to the host that actually served this document.
    /// </summary>
    public static string WithRequestServer(string openApiJson, HttpRequest request)
    {
        var origin = ResolveOrigin(request);
        var node = JsonNode.Parse(openApiJson)
            ?? throw new InvalidOperationException("openapi.json is empty.");
        node["servers"] = new JsonArray
        {
            new JsonObject
            {
                ["url"] = origin,
                ["description"] = "Current host",
            },
        };
        return node.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    public static string ResolveOrigin(HttpRequest request)
    {
        var proto = FirstHeaderValue(request.Headers["X-Forwarded-Proto"]);
        var host = FirstHeaderValue(request.Headers["X-Forwarded-Host"]);
        if (string.IsNullOrWhiteSpace(host))
        {
            host = request.Host.Value;
        }

        if (string.IsNullOrWhiteSpace(proto))
        {
            proto = request.Scheme;
        }

        return $"{proto}://{host}";
    }

    private static string? FirstHeaderValue(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        var first = value.Split(',')[0].Trim();
        return first.Length == 0 ? null : first;
    }

    [Function("OpenApiSwaggerUi")]
    public IActionResult SwaggerUi(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "swagger/ui")] HttpRequest req)
    {
        const string html = """
            <!DOCTYPE html>
            <html lang="en">
            <head>
              <meta charset="utf-8" />
              <title>maroon1 Functions — Swagger</title>
              <link rel="stylesheet" href="https://unpkg.com/swagger-ui-dist@5/swagger-ui.css" />
            </head>
            <body>
              <div id="swagger-ui"></div>
              <script src="https://unpkg.com/swagger-ui-dist@5/swagger-ui-bundle.js"></script>
              <script>
                window.ui = SwaggerUIBundle({
                  url: '/api/swagger.json',
                  dom_id: '#swagger-ui'
                });
              </script>
            </body>
            </html>
            """;

        return new ContentResult
        {
            Content = html,
            ContentType = "text/html; charset=utf-8",
            StatusCode = StatusCodes.Status200OK,
        };
    }
}
