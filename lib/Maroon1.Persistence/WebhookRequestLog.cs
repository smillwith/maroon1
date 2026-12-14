namespace Maroon1.Persistence;

public sealed record WebhookRequestLog(
    Guid Id,
    DateTimeOffset ReceivedAtUtc,
    string HttpMethod,
    string RequestPath,
    string? QueryString,
    string? ContentType,
    string? Body,
    string? ClientIp,
    string? UserAgent,
    string? HeadersJson,
    Guid CorrelationId);

public sealed record WebhookRequestLogInsert(
    DateTimeOffset ReceivedAtUtc,
    string HttpMethod,
    string RequestPath,
    string? QueryString,
    string? ContentType,
    string? Body,
    string? ClientIp,
    string? UserAgent,
    string? HeadersJson,
    Guid CorrelationId);