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
/// Each call starts a new project conversation with no subscriber or SQL context.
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
        if (!IsConfigured)
        {
            throw new InvalidOperationException(
                "Agent integration is not configured. Set Agent:ProjectEndpoint and Agent:AgentName (replace TBD placeholders).");
        }

        if (string.IsNullOrWhiteSpace(question))
        {
            throw new ArgumentException("Question is required.", nameof(question));
        }

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeoutCts.CancelAfter(TimeSpan.FromSeconds(_options.TimeoutSeconds));
        var ct = timeoutCts.Token;

        var projectEndpoint = new Uri(_options.ResolvedProjectEndpoint.TrimEnd('/'));
        var projectClient = new AIProjectClient(projectEndpoint, _credential);

        ConversationResource conversation = await projectClient.ProjectOpenAIClient
            .GetProjectConversationsClient()
            .CreateProjectConversationAsync(new ConversationCreationOptions(), ct);

        var agentReference = new AgentReference(name: _options.ResolvedAgentName);
        ProjectResponsesClient responsesClient = projectClient.ProjectOpenAIClient
            .GetProjectResponsesClientForAgent(agentReference, conversation.Id);

        ResponseResult response;
        try
        {
            response = await responsesClient.CreateResponseAsync(question.Trim(), previousResponseId: null, ct);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Foundry CreateResponseAsync failed for agent {AgentName}", _options.ResolvedAgentName);
            throw;
        }

        var answer = response.GetOutputText();
        if (string.IsNullOrWhiteSpace(answer))
        {
            throw new InvalidOperationException("Foundry agent returned an empty response.");
        }

        var responseId = response.Id ?? throw new InvalidOperationException("Foundry response did not include an id.");
        var status = response.Status?.ToString() ?? "unknown";

        return new AgentConversationResult(answer, conversation.Id, responseId, status);
    }
}