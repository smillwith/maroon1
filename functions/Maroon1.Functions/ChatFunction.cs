using Maroon1.Functions.Auth;
using Maroon1.Functions.Chat;
using Maroon1.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Maroon1.Functions;

public class ChatFunction(
    ISqlConnectionFactory sqlConnectionFactory,
    ISubscriberRepository subscribers,
    WebChatService webChat,
    JwtTokenService jwtTokenService,
    ILogger<ChatFunction> logger)
{
    [Function("ChatListMessages")]
    public async Task<IActionResult> ListMessages(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "chat/messages")] HttpRequest req,
        CancellationToken cancellationToken)
    {
        var gate = await AuthorizeAsync(req, cancellationToken);
        if (gate.Error is not null)
        {
            return gate.Error;
        }

        return new OkObjectResult(await webChat.ListAsync(gate.Subscriber!.Id, cancellationToken));
    }

    [Function("ChatSendMessage")]
    public async Task<IActionResult> SendMessage(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "chat/messages")] HttpRequest req,
        CancellationToken cancellationToken)
    {
        var gate = await AuthorizeAsync(req, cancellationToken);
        if (gate.Error is not null)
        {
            return gate.Error;
        }

        var payload = await req.ReadFromJsonAsync<ChatSendRequest>(cancellationToken);
        if (!ChatLimits.TryNormalizeBody(payload?.Body, out var text, out var error))
        {
            return new BadRequestObjectResult(new AuthErrorResponse
            {
                Error = "invalid_body",
                Message = error ?? "Invalid message.",
            });
        }

        var correlationId = WebhookRequestMetadata.ResolveCorrelationId(req);
        logger.LogInformation(
            "Web chat message queued. SubscriberId={SubscriberId} CorrelationId={CorrelationId}",
            gate.Subscriber!.Id,
            correlationId);
        return new OkObjectResult(await webChat.EnqueueSendAsync(
            gate.Subscriber.Id,
            text,
            correlationId,
            cancellationToken));
    }

    private async Task<(Subscriber? Subscriber, IActionResult? Error)> AuthorizeAsync(
        HttpRequest req,
        CancellationToken cancellationToken)
    {
        if (!sqlConnectionFactory.IsConfigured)
        {
            return (null, Unavailable("sql_not_configured", "Set ConnectionStrings:Maroon1."));
        }

        if (!jwtTokenService.IsConfigured)
        {
            return (null, Unavailable("auth_not_configured", "Set Auth:JwtSigningKey."));
        }

        var header = req.Headers.Authorization.ToString();
        if (!jwtTokenService.TryReadSubscriberId(header, out var subscriberId))
        {
            return (null, new ObjectResult(new AuthErrorResponse
            {
                Error = "unauthorized",
                Message = "Sign in to continue.",
            })
            {
                StatusCode = StatusCodes.Status401Unauthorized,
            });
        }

        var subscriber = await subscribers.GetByIdAsync(subscriberId, cancellationToken);
        if (subscriber is null || !subscriber.IsActive)
        {
            return (null, new ObjectResult(new AuthErrorResponse
            {
                Error = "unauthorized",
                Message = "Sign in to continue.",
            })
            {
                StatusCode = StatusCodes.Status401Unauthorized,
            });
        }

        return (subscriber, null);
    }

    private static IActionResult Unavailable(string error, string message) =>
        new ObjectResult(new AuthErrorResponse { Error = error, Message = message })
        {
            StatusCode = StatusCodes.Status503ServiceUnavailable,
        };

    public static IReadOnlyList<ChatMessageDto> Map(IReadOnlyList<Message> messages)
    {
        return messages.Select(m => new ChatMessageDto
        {
            Id = m.Id,
            Role = string.Equals(m.Direction, nameof(MessageDirection.Outbound), StringComparison.Ordinal)
                ? "agent"
                : "user",
            Channel = m.Channel,
            Body = m.Body,
            CreatedAt = m.CreatedAt,
        }).ToList();
    }
}
