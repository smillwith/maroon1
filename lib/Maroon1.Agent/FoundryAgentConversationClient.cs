using Azure.AI.Extensions.OpenAI;
using Azure.AI.Projects;
using Azure.Identity;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using OpenAI.Conversations;
using OpenAI.Responses;

namespace Maroon1.Agent;

/// <summary>
/// Foundry agent chat using the Microsoft Foundry Projects SDK
/// (Microsoft Foundry quickstart: Chat with the agent).
/// </summary>
public sealed class FoundryAgentConversationClient(
    IOptions<AgentOptions> options,
    ILogger<FoundryAgentConversationClient> logger) : IAgentConversationClient
{
    private readonly AgentOptions _options = options.Value;
    private readonly DefaultAzureCredential _credential = new();

    public bool IsConfigured => _options.IsConfigured;

    public async Task<AgentConversationResult> AskAsync(string question, CancellationToken cancellationToken = default)
    {
        var invocation = await InvokeAsync(new AgentInvocationRequest(question), cancellationToken);
        if (string.IsNullOrWhiteSpace(invocation.OutputText))
        {
            throw new InvalidOperationException("Foundry agent returned an empty response.");
        }

        var responseId = invocation.ResponseId
            ?? throw new InvalidOperationException("Foundry response did not include an id.");

        return new AgentConversationResult(
            invocation.OutputText,
            invocation.FoundryConversationId,
            responseId,
            invocation.ResponseStatus);
    }

    public async Task<AgentInvocationResult> InvokeAsync(
        AgentInvocationRequest request,
        CancellationToken cancellationToken = default)
    {
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Agent integration is not configured. Set Agent:ProjectEndpoint and Agent:AgentName (replace TBD placeholders).");
        }

        if (string.IsNullOrWhiteSpace(request.InputText))
        {
            throw new ArgumentException("Input text is required.", nameof(request));
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        var ct = timeoutCts.Token;

        var projectEndpoint = new Uri(_options.ResolvedProjectEndpoint.TrimEnd('/'));
        var projectClient = new AIProjectClient(projectEndpoint, _credential);

        var conversationId = request.FoundryConversationId;
        if (string.IsNullOrWhiteSpace(conversationId))
        {
            ConversationResource conversation = await projectClient.ProjectOpenAIClient
                .GetProjectConversationsClient()
                .CreateProjectConversationAsync(new ConversationCreationOptions(), ct);
            conversationId = conversation.Id;
        }

        var agentName = !string.IsNullOrWhiteSpace(request.FoundryAgentName)
            ? request.FoundryAgentName.Trim()
            : _options.ResolvedAgentName;
        var agentReference = new AgentReference(name: agentName);
        ProjectResponsesClient responsesClient = projectClient.ProjectOpenAIClient
            .GetProjectResponsesClientForAgent(agentReference, conversationId);

        ResponseResult response;
        try
        {
            response = await responsesClient.CreateResponseAsync(
                request.InputText.Trim(),
                previousResponseId: string.IsNullOrWhiteSpace(request.PreviousResponseId)
                    ? null
                    : request.PreviousResponseId,
                ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Foundry CreateResponseAsync failed for agent {AgentName}", agentName);
            throw;
        }

        var answer = response.GetOutputText();
        var responseId = response.Id;
        var status = response.Status?.ToString() ?? "unknown";
        var raw = $"status={status}; responseId={responseId}; output={answer}";

        return new AgentInvocationResult(conversationId, responseId, status, answer, raw);
    }
}
