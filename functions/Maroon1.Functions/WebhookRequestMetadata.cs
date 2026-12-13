using System.Text.Json;
using Maroon1.Persistence;
using Microsoft.AspNetCore.Http;

namespace Maroon1.Functions;

internal static class WebhookRequestMetadata
{
    private static readonly string[] HeadersToCapture =
    [
        "X-Twilio-Signature",
        "X-Request-Id",
        "X-Correlation-Id",
        "X-Forwarded-For",
        "X-Forwarded-Proto",
        "X-Forwarded-Host",
    ];

    public static async Task<(string? Body, WebhookRequestLogInsert Payload)> CaptureAsync(
        HttpRequest request,
        Guid correlationId,
        CancellationToken cancellationToken)
    {
        request.EnableBuffering();
        string? body;
        using (var reader = new StreamReader(request.Body, leaveOpen: true))
        {
            body = await reader.ReadToEndAsync(cancellationToken);
        }

        request.Body.Position = 0;

        var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var headerName in HeadersToCapture)
        {
            if (request.Headers.TryGetValue(headerName, out var values) && values.Count > 0)
            {
                headers[headerName] = values.ToString();
            }
        }

        var clientIp = ResolveClientIp(request);
        var payload = new WebhookRequestLogInsert(
            ReceivedAtUtc: DateTimeOffset.UtcNow,
            HttpMethod: request.Method,
            RequestPath: request.Path,
            QueryString: request.QueryString.HasValue ? request.QueryString.Value : null,
            ContentType: request.ContentType,
            Body: body,
            ClientIp: clientIp,
            UserAgent: request.Headers.UserAgent.ToString(),
            HeadersJson: headers.Count > 0 ? JsonSerializer.Serialize(headers) : null,
            CorrelationId: correlationId);

        return (body, payload);
    }

    public static Guid ResolveCorrelationId(HttpRequest request)
    {
        if (request.Headers.TryGetValue("X-Correlation-Id", out var values)
            && Guid.TryParse(values.FirstOrDefault(), out var fromHeader))
        {
            return fromHeader;
        }

        return Guid.NewGuid();
    }

    private static string? ResolveClientIp(HttpRequest request)
    {
        if (request.Headers.TryGetValue("X-Forwarded-For", out var forwarded) && forwarded.Count > 0)
        {
            var first = forwarded.ToString().Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
            if (first.Length > 0)
            {
                return first[0];
            }
        }

        return request.HttpContext.Connection.RemoteIpAddress?.ToString();
    }
}