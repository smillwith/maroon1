namespace Maroon1.Agent;

/// <summary>
/// Foundry project conversation client. Test path starts a new conversation; SMS/web turns may reuse ids.
/// </summary>
public interface IAgentConversationClient
{
    bool IsConfigured { get; }

    Task<AgentConversationResult> AskAsync(string question, CancellationToken cancellationToken = default);

    Task<AgentInvocationResult> InvokeAsync(
        AgentInvocationRequest request,
        CancellationToken cancellationToken = default);
}