using Maroon1.Functions.Auth;
using Maroon1.Functions.Twilio;
using Maroon1.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maroon1.Functions.Chat;

public sealed class SmsInboundProcessor(
    ISqlConnectionFactory sqlConnectionFactory,
    ISubscriberRepository subscribers,
    IChatStore chatStore,
    IMessageProtector messageProtector,
    ISubscriberMessageKeyProvider messageKeys,
    AgentChatService agentChat,
    ISmsSender smsSender,
    IOptions<TwilioOptions> twilioOptions,
    ILogger<SmsInboundProcessor> logger)
{
    public const string FallbackSidPrefix = "local-";

    private readonly TwilioOptions _twilio = twilioOptions.Value;

    public async Task<(int StatusCode, SmsInboundResult Result)> ProcessAsync(
        HttpRequest request,
        string? body,
        string? contentType,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        if (!TwilioFormParser.LooksLikeTwilio(body, contentType))
        {
            return (StatusCodes.Status200OK, new SmsInboundResult(false, "not_twilio"));
        }

        var form = TwilioFormParser.Parse(body!);
        var signature = request.Headers["X-Twilio-Signature"].FirstOrDefault();
        var url = TwilioWebhookUrl.Resolve(request, _twilio);

        if (_twilio.HasAuthToken)
        {
            if (!TwilioRequestValidator.IsValid(_twilio.AuthToken, url, form, signature))
            {
                logger.LogWarning(
                    "Twilio signature validation failed. CorrelationId={CorrelationId} Url={Url}",
                    correlationId,
                    url);
                return (StatusCodes.Status403Forbidden, new SmsInboundResult(false, "invalid_signature"));
            }
        }
        else
        {
            logger.LogWarning(
                "Twilio AuthToken is not set; accepting unsigned SMS form. CorrelationId={CorrelationId}",
                correlationId);
        }

        if (!sqlConnectionFactory.IsConfigured)
        {
            return (StatusCodes.Status200OK, new SmsInboundResult(false, "sql_not_configured"));
        }

        form.TryGetValue("MessageSid", out var messageSid);
        form.TryGetValue("From", out var from);
        form.TryGetValue("Body", out var smsBody);
        messageSid = string.IsNullOrWhiteSpace(messageSid) ? $"{FallbackSidPrefix}{correlationId:N}" : messageSid.Trim();

        if (!PhoneNumbers.TryNormalize(from, out var phone))
        {
            logger.LogWarning("Inbound SMS From was not E.164. CorrelationId={CorrelationId}", correlationId);
            return (StatusCodes.Status200OK, new SmsInboundResult(false, "invalid_from"));
        }

        var subscriber = await subscribers.GetByPhoneAsync(phone, cancellationToken);
        if (subscriber is null)
        {
            await TrySendAsync(phone, _twilio.EnrollMessage, cancellationToken);
            return (StatusCodes.Status200OK, new SmsInboundResult(true, "unregistered", OutboundSent: smsSender.CanSend));
        }

        if (string.IsNullOrWhiteSpace(subscriber.LastChatAgentId))
        {
            logger.LogInformation(
                "Inbound SMS without LastChatAgentId; skipping transcript and agent. SubscriberId={SubscriberId} CorrelationId={CorrelationId}",
                subscriber.Id,
                correlationId);
            return (StatusCodes.Status200OK, new SmsInboundResult(true, "agent_not_selected"));
        }

        var chatAgentId = subscriber.LastChatAgentId;

        if (await chatStore.TryAppendAcceptedMessageAsync(
                new AcceptedMessageInsert(
                    subscriber.Id,
                    chatAgentId,
                    MessageDirection.Inbound,
                    MessageChannel.Sms,
                    smsBody ?? "",
                    TwilioMessageSid: messageSid),
                cancellationToken) is not { } inbound)
        {
            return (StatusCodes.Status200OK, new SmsInboundResult(true, "empty_body"));
        }

        if (inbound.AlreadyExisted)
        {
            logger.LogInformation(
                "Duplicate Twilio MessageSid {MessageSid}; skipping agent. CorrelationId={CorrelationId}",
                messageSid,
                correlationId);
            return (StatusCodes.Status200OK, new SmsInboundResult(true, Duplicate: true, InboundPersisted: true));
        }

        var inboundBody = inbound.Message.Body;
        if (messageProtector.IsProtected(inboundBody))
        {
            var key = await messageKeys.GetKeyAsync(subscriber.Id, cancellationToken);
            if (key is null
                || !messageProtector.TryUnprotect(key, inboundBody, out inboundBody))
            {
                logger.LogWarning(
                    "Could not decrypt inbound SMS transcript for agent. SubscriberId={SubscriberId}",
                    subscriber.Id);
                inboundBody = "";
            }
        }

        AgentChatTurnResult agentResult;
        try
        {
            agentResult = await agentChat.GenerateAcceptedReplyAsync(
                subscriber.Id,
                chatAgentId,
                inboundBody,
                MessageChannel.Sms,
                correlationId,
                cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Agent turn failed. CorrelationId={CorrelationId}", correlationId);
            await TrySendAsync(phone, _twilio.AgentFailureMessage, cancellationToken);
            return (StatusCodes.Status200OK, new SmsInboundResult(
                true,
                "agent_error",
                InboundPersisted: true,
                OutboundSent: smsSender.CanSend,
                AgentStatus: AgentRequestStatus.Error));
        }

        if (agentResult.Status != AgentRequestStatus.Accepted || string.IsNullOrWhiteSpace(agentResult.Answer))
        {
            await TrySendAsync(phone, _twilio.AgentFailureMessage, cancellationToken);
            return (StatusCodes.Status200OK, new SmsInboundResult(
                true,
                "agent_not_accepted",
                InboundPersisted: true,
                OutboundSent: smsSender.CanSend,
                AgentStatus: agentResult.Status));
        }

        var sent = await TrySendAsync(phone, agentResult.Answer, cancellationToken);
        return (StatusCodes.Status200OK, new SmsInboundResult(
            true,
            InboundPersisted: true,
            OutboundSent: sent,
            AgentStatus: agentResult.Status));
    }

    private async Task<bool> TrySendAsync(string to, string body, CancellationToken cancellationToken)
    {
        if (!smsSender.CanSend)
        {
            logger.LogInformation("Twilio outbound is not configured; skip SMS to {Phone}", to);
            return false;
        }

        try
        {
            await smsSender.SendAsync(to, body, cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Failed to send SMS to {Phone}", to);
            return false;
        }
    }
}
