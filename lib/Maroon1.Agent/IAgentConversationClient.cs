namespace Maroon1.Agent;

/// <summary>
/// Starts a Foundry conversation (thread), sends a user question, runs the configured agent, and returns the reply text.
/// </summary>
public interface IAgentConversationClient
{
    bool IsConfigured { get; }

    Task<AgentConversationResult> AskAsync(string question, CancellationToken cancellationToken = default);
}