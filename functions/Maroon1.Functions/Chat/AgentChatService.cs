using Maroon1.Agent;
using Maroon1.Persistence;
using Microsoft.Extensions.Logging;

namespace Maroon1.Functions.Chat;

public sealed class AgentChatService(
    IChatStore chatStore,
    IAgentRequestLogRepository agentRequestLogs,
    IMessageProtector messageProtector,
    ISubscriberMessageKeyProvider messageKeys,
    IAgentConversationClient agentClient,
    IChatAgentRepository chatAgents,
    ILogger<AgentChatService> logger)
{
    public const int RecentMessageWindow = IChatStore.DefaultRecentMessageTake;
    public const int RecapLookback = 100;

    public async Task<AgentChatTurnResult> GenerateAcceptedReplyAsync(
        Guid subscriberId,
        string chatAgentId,
        string userText,
        MessageChannel channel,
        Guid correlationId,
        CancellationToken cancellationToken = default) =>
        await GenerateAcceptedReplyCoreAsync(
            subscriberId,
            chatAgentId,
            userText,
            channel,
            correlationId,
            existingLogId: null,
            cancellationToken);

    public async Task<Guid> CreatePendingWebTurnAsync(
        Guid subscriberId,
        string chatAgentId,
        string userText,
        Guid correlationId,
        CancellationToken cancellationToken = default)
    {
        _ = await ResolveChatAgentAsync(chatAgentId, cancellationToken);
        var conversation = await chatStore.GetActiveConversationAsync(subscriberId, chatAgentId, cancellationToken);
        return await chatStore.LogAgentAttemptAsync(
            new AgentRequestLogInsert(
                subscriberId,
                conversation?.Id,
                chatAgentId,
                MessageChannel.Web,
                correlationId,
                AgentRequestStatus.Pending,
                userText.Trim()),
            cancellationToken);
    }

    public async Task<AgentChatTurnResult> ProcessPendingTurnAsync(
        Guid agentRequestLogId,
        CancellationToken cancellationToken = default)
    {
        var log = await agentRequestLogs.GetByIdAsync(agentRequestLogId, cancellationToken);
        if (log is null)
        {
            logger.LogWarning("Agent turn log {AgentRequestLogId} was not found; skipping.", agentRequestLogId);
            return new AgentChatTurnResult(AgentRequestStatus.Error, null, agentRequestLogId, null, null);
        }

        if (log.CompletedAt is not null)
        {
            return new AgentChatTurnResult(
                log.Status,
                null,
                log.Id,
                log.FoundryConversationId,
                log.FoundryResponseId);
        }

        if (log.SubscriberId is not { } subscriberId
            || string.IsNullOrWhiteSpace(log.ChatAgentId)
            || string.IsNullOrWhiteSpace(log.RequestBody))
        {
            await chatStore.CompleteAgentAttemptAsync(
                new AgentRequestLogComplete(
                    log.Id,
                    AgentRequestStatus.Error,
                    ResponseBody: null,
                    Error: "invalid_turn_log",
                    FoundryConversationId: null,
                    FoundryResponseId: null,
                    DateTime.UtcNow),
                cancellationToken);
            return new AgentChatTurnResult(AgentRequestStatus.Error, null, log.Id, null, null);
        }

        if (!Enum.TryParse<MessageChannel>(log.Channel, ignoreCase: false, out var channel))
        {
            channel = MessageChannel.Web;
        }

        var userText = await UnprotectForSubscriberAsync(subscriberId, log.RequestBody, cancellationToken)
            ?? log.RequestBody
            ?? "";

        return await GenerateAcceptedReplyCoreAsync(
            subscriberId,
            log.ChatAgentId,
            userText,
            channel,
            log.CorrelationId,
            log.Id,
            cancellationToken);
    }

    private async Task<AgentChatTurnResult> GenerateAcceptedReplyCoreAsync(
        Guid subscriberId,
        string chatAgentId,
        string userText,
        MessageChannel channel,
        Guid correlationId,
        Guid? existingLogId,
        CancellationToken cancellationToken)
    {
        var chatAgent = await ResolveChatAgentAsync(chatAgentId, cancellationToken);

        if (!agentClient.IsConfigured)
        {
            logger.LogWarning(
                "Agent is not configured; skipping reply. SubscriberId={SubscriberId} ChatAgentId={ChatAgentId} CorrelationId={CorrelationId}",
                subscriberId,
                chatAgentId,
                correlationId);
            if (existingLogId is { } openLogId)
            {
                await chatStore.CompleteAgentAttemptAsync(
                    new AgentRequestLogComplete(
                        openLogId,
                        AgentRequestStatus.Error,
                        ResponseBody: null,
                        Error: "agent_not_configured",
                        FoundryConversationId: null,
                        FoundryResponseId: null,
                        DateTime.UtcNow),
                    cancellationToken);
            }

            return new AgentChatTurnResult(AgentRequestStatus.Error, null, existingLogId, null, null);
        }

        var foundryAgentName = chatAgent.FoundryAgentName;

        var conversation = await chatStore.GetActiveConversationAsync(subscriberId, chatAgentId, cancellationToken);
        var history = await chatStore.ListRecentMessagesAsync(subscriberId, chatAgentId, RecapLookback, cancellationToken);
        IReadOnlyList<Message> recent = history.Count <= RecentMessageWindow
            ? history
            : history.Skip(history.Count - RecentMessageWindow).ToList();
        IReadOnlyList<Message> older = history.Count <= RecentMessageWindow
            ? []
            : history.Take(history.Count - RecentMessageWindow).ToList();

        var foundryConversationId = conversation?.FoundryConversationId;
        var foundryResponseId = conversation?.FoundryLastResponseId;
        var canReuse = !string.IsNullOrWhiteSpace(foundryConversationId)
            && !string.IsNullOrWhiteSpace(foundryResponseId);

        string? recap = null;
        if (!canReuse && older.Count > 0)
        {
            recap = await TryRecapAsync(
                subscriberId,
                conversation?.Id,
                chatAgentId,
                foundryAgentName,
                channel,
                correlationId,
                older,
                cancellationToken);
        }

        var input = canReuse
            ? userText.Trim()
            : AgentContextPrompt.BuildUserTurn(
                recap,
                await ToHistoryAsync(subscriberId, recent, cancellationToken));

        var request = new AgentInvocationRequest(
            input,
            canReuse ? foundryConversationId : null,
            canReuse ? foundryResponseId : null,
            foundryAgentName);

        try
        {
            return await InvokeAndPersistAsync(
                subscriberId,
                conversation?.Id,
                chatAgentId,
                foundryAgentName,
                channel,
                correlationId,
                request,
                existingLogId,
                cancellationToken);
        }
        catch (Exception ex) when (canReuse)
        {
            logger.LogWarning(
                ex,
                "Foundry conversation reuse failed; falling back to recap + recent messages. SubscriberId={SubscriberId} ChatAgentId={ChatAgentId}",
                subscriberId,
                chatAgentId);

            recap ??= older.Count > 0
                ? await TryRecapAsync(
                    subscriberId,
                    conversation?.Id,
                    chatAgentId,
                    foundryAgentName,
                    channel,
                    correlationId,
                    older,
                    cancellationToken)
                : null;
            var fallback = new AgentInvocationRequest(
                AgentContextPrompt.BuildUserTurn(
                    recap,
                    await ToHistoryAsync(subscriberId, recent, cancellationToken)),
                FoundryAgentName: foundryAgentName);
            return await InvokeAndPersistAsync(
                subscriberId,
                conversation?.Id,
                chatAgentId,
                foundryAgentName,
                channel,
                correlationId,
                fallback,
                existingLogId: null,
                cancellationToken);
        }
    }

    private async Task<ChatAgent> ResolveChatAgentAsync(string chatAgentId, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(chatAgentId))
        {
            throw new ChatAgentNotFoundException(chatAgentId ?? "");
        }

        var row = await chatAgents.GetByIdAsync(chatAgentId.Trim(), cancellationToken);
        if (row is null || !row.IsActive)
        {
            throw new ChatAgentNotFoundException(chatAgentId);
        }

        return row;
    }

    private async Task<string?> TryRecapAsync(
        Guid subscriberId,
        Guid? conversationId,
        string chatAgentId,
        string foundryAgentName,
        MessageChannel channel,
        Guid correlationId,
        IReadOnlyList<Message> older,
        CancellationToken cancellationToken)
    {
        var recapPrompt = AgentContextPrompt.BuildRecapRequest(
            await ToHistoryAsync(subscriberId, older, cancellationToken));
        var logId = await chatStore.LogAgentAttemptAsync(
            new AgentRequestLogInsert(
                subscriberId,
                conversationId,
                chatAgentId,
                channel,
                correlationId,
                AgentRequestStatus.Pending,
                recapPrompt),
            cancellationToken);

        try
        {
            var invocation = await agentClient.InvokeAsync(
                new AgentInvocationRequest(recapPrompt, FoundryAgentName: foundryAgentName),
                cancellationToken);
            var status = Classify(invocation);
            await chatStore.CompleteAgentAttemptAsync(
                new AgentRequestLogComplete(
                    logId,
                    status,
                    invocation.RawResponse,
                    Error: status == AgentRequestStatus.Accepted ? null : "recap_unusable",
                    invocation.FoundryConversationId,
                    invocation.ResponseId,
                    DateTime.UtcNow),
                cancellationToken);

            return status == AgentRequestStatus.Accepted ? invocation.OutputText : null;
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Conversation recap call failed. SubscriberId={SubscriberId}", subscriberId);
            await chatStore.CompleteAgentAttemptAsync(
                new AgentRequestLogComplete(
                    logId,
                    AgentRequestStatus.Error,
                    ResponseBody: ex.ToString(),
                    Error: ex.Message,
                    FoundryConversationId: null,
                    FoundryResponseId: null,
                    DateTime.UtcNow),
                cancellationToken);
            return null;
        }
    }

    private async Task<AgentChatTurnResult> InvokeAndPersistAsync(
        Guid subscriberId,
        Guid? conversationId,
        string chatAgentId,
        string foundryAgentName,
        MessageChannel channel,
        Guid correlationId,
        AgentInvocationRequest request,
        Guid? existingLogId,
        CancellationToken cancellationToken)
    {
        var logId = existingLogId
            ?? await chatStore.LogAgentAttemptAsync(
                new AgentRequestLogInsert(
                    subscriberId,
                    conversationId,
                    chatAgentId,
                    channel,
                    correlationId,
                    AgentRequestStatus.Pending,
                    request.InputText),
                cancellationToken);

        AgentInvocationResult invocation;
        try
        {
            invocation = await agentClient.InvokeAsync(request, cancellationToken);
        }
        catch (Exception ex)
        {
            await chatStore.CompleteAgentAttemptAsync(
                new AgentRequestLogComplete(
                    logId,
                    AgentRequestStatus.Error,
                    ResponseBody: ex.ToString(),
                    Error: ex.Message,
                    FoundryConversationId: null,
                    FoundryResponseId: null,
                    DateTime.UtcNow),
                cancellationToken);
            throw;
        }

        var status = Classify(invocation);
        await chatStore.CompleteAgentAttemptAsync(
            new AgentRequestLogComplete(
                logId,
                status,
                invocation.RawResponse,
                Error: status == AgentRequestStatus.Accepted ? null : status,
                invocation.FoundryConversationId,
                invocation.ResponseId,
                DateTime.UtcNow),
            cancellationToken);

        if (status != AgentRequestStatus.Accepted || string.IsNullOrWhiteSpace(invocation.OutputText))
        {
            return new AgentChatTurnResult(
                status,
                null,
                logId,
                invocation.FoundryConversationId,
                invocation.ResponseId);
        }

        await chatStore.TryAppendAcceptedMessageAsync(
            new AcceptedMessageInsert(
                subscriberId,
                chatAgentId,
                MessageDirection.Outbound,
                channel,
                invocation.OutputText,
                AgentRequestLogId: logId,
                FoundryConversationId: invocation.FoundryConversationId,
                FoundryLastResponseId: invocation.ResponseId),
            cancellationToken);

        return new AgentChatTurnResult(
            AgentRequestStatus.Accepted,
            invocation.OutputText,
            logId,
            invocation.FoundryConversationId,
            invocation.ResponseId);
    }

    internal static string Classify(AgentInvocationResult invocation)
    {
        var status = invocation.ResponseStatus ?? "";
        if (status.Contains("Fail", StringComparison.OrdinalIgnoreCase)
            || status.Contains("Error", StringComparison.OrdinalIgnoreCase)
            || status.Contains("Cancel", StringComparison.OrdinalIgnoreCase))
        {
            return AgentRequestStatus.Error;
        }

        if (status.Contains("Incomplete", StringComparison.OrdinalIgnoreCase)
            || status.Contains("block", StringComparison.OrdinalIgnoreCase)
            || status.Contains("filter", StringComparison.OrdinalIgnoreCase)
            || ContainsBlocked(invocation.OutputText)
            || ContainsBlocked(invocation.RawResponse))
        {
            return AgentRequestStatus.Blocked;
        }

        if (string.IsNullOrWhiteSpace(invocation.OutputText))
        {
            return AgentRequestStatus.Empty;
        }

        return AgentRequestStatus.Accepted;
    }

    private static bool ContainsBlocked(string? text) =>
        !string.IsNullOrWhiteSpace(text)
        && (text.Contains("content_filter", StringComparison.OrdinalIgnoreCase)
            || text.Contains("content filter", StringComparison.OrdinalIgnoreCase));

    private async Task<List<AgentHistoryLine>> ToHistoryAsync(
        Guid subscriberId,
        IReadOnlyList<Message> messages,
        CancellationToken cancellationToken)
    {
        var lines = new List<AgentHistoryLine>(messages.Count);
        foreach (var message in messages)
        {
            var role = string.Equals(message.Direction, nameof(MessageDirection.Outbound), StringComparison.Ordinal)
                ? AgentContextPrompt.AgentRole
                : AgentContextPrompt.SubscriberRole;
            var body = await UnprotectForSubscriberAsync(subscriberId, message.Body, cancellationToken) ?? message.Body;
            lines.Add(new AgentHistoryLine(role, body));
        }

        return lines;
    }

    private async Task<string?> UnprotectForSubscriberAsync(
        Guid subscriberId,
        string? stored,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(stored) || !messageProtector.IsProtected(stored))
        {
            return stored;
        }

        var key = await messageKeys.GetKeyAsync(subscriberId, cancellationToken);
        if (key is null)
        {
            logger.LogWarning(
                "Protected message text without a subscriber key. SubscriberId={SubscriberId}",
                subscriberId);
            return null;
        }

        return messageProtector.TryUnprotect(key, stored, out var plaintext)
            ? plaintext
            : null;
    }
}