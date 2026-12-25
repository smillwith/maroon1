using Maroon1.Functions.Auth;
using Maroon1.Functions.Chat;
using Maroon1.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maroon1.Functions;

public class ChatFunction(
    ISqlConnectionFactory sqlConnectionFactory,
    ISubscriberRepository subscribers,
    IChatAgentRepository chatAgents,
    IChatStore chatStore,
    IAgentRequestLogRepository agentRequestLogs,
    AgentChatService agentChat,
    IChatAgentTurnQueue agentTurnQueue,
    JwtTokenService jwtTokenService,
    IOptions<ChatOptions> chatOptions,
    ILogger<ChatFunction> logger)
{
    [Function("ChatListAgents")]
    public async Task<IActionResult> ListAgents(
        [HttpTrigger(AuthorizationLevel.Anonymous, "get", Route = "chat/agents")] HttpRequest req,
        CancellationToken cancellationToken)
    {
        var gate = await AuthorizeAsync(req, cancellationToken);
        if (gate.Error is not null)
        {
            return gate.Error;
        }

        var agents = await chatAgents.ListActiveAsync(cancellationToken);
        var assetBase = chatOptions.Value.AgentSchemaLocation;
        return new OkObjectResult(new ChatAgentsResponse
        {
            Agents = agents.Select(a => new ChatAgentDto
            {
                Id = a.Id,
                DisplayName = a.DisplayName,
                Description = a.Description,
                AvatarUrl = ChatAgentAvatarUrls.Resolve(assetBase, a.Id, a.AvatarFileName),
            }).ToList(),
        });
    }

    [Function("ChatSetActiveAgent")]
    public async Task<IActionResult> SetActiveAgent(
        [HttpTrigger(AuthorizationLevel.Anonymous, "put", Route = "chat/active-agent")] HttpRequest req,
        CancellationToken cancellationToken)
    {
        var gate = await AuthorizeAsync(req, cancellationToken);
        if (gate.Error is not null)
        {
            return gate.Error;
        }

        var body = await req.ReadFromJsonAsync<ChatActiveAgentRequest>(cancellationToken);
        if (string.IsNullOrWhiteSpace(body?.ChatAgentId))
        {
            return new BadRequestObjectResult(new AuthErrorResponse
            {
                Error = "invalid_body",
                Message = "chatAgentId is required.",
            });
        }

        var chatAgentId = body.ChatAgentId.Trim();
        var (agent, agentError) = await ChatAgentResolver.ValidateActiveAsync(chatAgents, chatAgentId, cancellationToken);
        if (agentError is not null)
        {
            return agentError;
        }

        _ = agent;
        await subscribers.UpdateLastChatAgentIdAsync(gate.Subscriber!.Id, chatAgentId, cancellationToken);
        return new OkObjectResult(new ChatActiveAgentResponse { LastChatAgentId = chatAgentId });
    }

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

        var chatAgentId = ChatAgentResolver.ResolveId(req.Query["chatAgentId"], gate.Subscriber!);
        if (string.IsNullOrWhiteSpace(chatAgentId))
        {
            return AgentNotSelected();
        }

        var (agent, agentError) = await ChatAgentResolver.ValidateActiveAsync(chatAgents, chatAgentId, cancellationToken);
        if (agentError is not null)
        {
            return agentError;
        }

        _ = agent;
        var subscriberId = gate.Subscriber!.Id;
        var messages = await chatStore.ListRecentMessagesAsync(
            subscriberId,
            chatAgentId,
            IChatStore.DefaultRecentMessageTake,
            cancellationToken);
        var agentStatus = await ResolveAgentStatusAsync(subscriberId, chatAgentId, cancellationToken);
        return new OkObjectResult(new ChatMessagesResponse
        {
            Messages = Map(messages),
            AgentStatus = agentStatus,
            ChatAgentId = chatAgentId,
        });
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

        var chatAgentId = ChatAgentResolver.ResolveId(payload?.ChatAgentId, gate.Subscriber!);
        if (string.IsNullOrWhiteSpace(chatAgentId))
        {
            return AgentNotSelected();
        }

        var (agent, agentError) = await ChatAgentResolver.ValidateActiveAsync(chatAgents, chatAgentId, cancellationToken);
        if (agentError is not null)
        {
            return agentError;
        }

        _ = agent;
        var correlationId = WebhookRequestMetadata.ResolveCorrelationId(req);
        var subscriberId = gate.Subscriber!.Id;

        await subscribers.UpdateLastChatAgentIdAsync(subscriberId, chatAgentId, cancellationToken);
        await SupersedeOpenTurnsAsync(subscriberId, chatAgentId, cancellationToken);

        await chatStore.TryAppendAcceptedMessageAsync(
            new AcceptedMessageInsert(
                subscriberId,
                chatAgentId,
                MessageDirection.Inbound,
                MessageChannel.Web,
                text),
            cancellationToken);

        Guid logId;
        try
        {
            logId = await agentChat.CreatePendingWebTurnAsync(
                subscriberId,
                chatAgentId,
                text,
                correlationId,
                cancellationToken);
        }
        catch (ChatAgentNotFoundException ex)
        {
            return new BadRequestObjectResult(new AuthErrorResponse
            {
                Error = "invalid_agent",
                Message = ex.Message,
            });
        }

        try
        {
            await agentTurnQueue.EnqueueAsync(
                new ChatAgentTurnQueueMessage
                {
                    AgentRequestLogId = logId,
                    SubscriberId = subscriberId,
                    ChatAgentId = chatAgentId,
                    CorrelationId = correlationId,
                    Channel = nameof(MessageChannel.Web),
                },
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to enqueue web chat agent turn. CorrelationId={CorrelationId}", correlationId);
            await chatStore.CompleteAgentAttemptAsync(
                new AgentRequestLogComplete(
                    logId,
                    AgentRequestStatus.Error,
                    ResponseBody: null,
                    Error: "enqueue_failed",
                    FoundryConversationId: null,
                    FoundryResponseId: null,
                    DateTime.UtcNow),
                cancellationToken);
            return Unavailable("queue_unavailable", "Could not queue the agent reply. Try again in a moment.");
        }

        var messages = await chatStore.ListRecentMessagesAsync(
            subscriberId,
            chatAgentId,
            IChatStore.DefaultRecentMessageTake,
            cancellationToken);
        return new OkObjectResult(new ChatMessagesResponse
        {
            Messages = Map(messages),
            AgentStatus = AgentRequestStatus.Pending,
            ChatAgentId = chatAgentId,
        });
    }

    private async Task<string?> ResolveAgentStatusAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken)
    {
        var open = await agentRequestLogs.GetLatestOpenForSubscriberAgentAsync(
            subscriberId,
            chatAgentId,
            cancellationToken);
        if (open is null)
        {
            return null;
        }

        if (open.Status == AgentRequestStatus.Pending
            && open.CreatedAt < DateTime.UtcNow.AddMinutes(-2))
        {
            return AgentRequestStatus.Error;
        }

        return open.Status;
    }

    private async Task SupersedeOpenTurnsAsync(
        Guid subscriberId,
        string chatAgentId,
        CancellationToken cancellationToken)
    {
        for (var i = 0; i < 5; i++)
        {
            var open = await agentRequestLogs.GetLatestOpenForSubscriberAgentAsync(
                subscriberId,
                chatAgentId,
                cancellationToken);
            if (open is null)
            {
                return;
            }

            await chatStore.CompleteAgentAttemptAsync(
                new AgentRequestLogComplete(
                    open.Id,
                    AgentRequestStatus.Error,
                    ResponseBody: null,
                    Error: "superseded",
                    FoundryConversationId: null,
                    FoundryResponseId: null,
                    DateTime.UtcNow),
                cancellationToken);
        }
    }

    private static IActionResult AgentNotSelected() =>
        new BadRequestObjectResult(new AuthErrorResponse
        {
            Error = "agent_not_selected",
            Message = "Select a chat agent before continuing.",
        });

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