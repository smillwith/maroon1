namespace Maroon1.Agent;

/// <summary>
/// Starts a new Foundry project conversation, sends a user question to the configured agent, and returns the reply text.
/// </summary>
public interface IAgentConversationClient
{
    bool IsConfigured { get; }

    Task<AgentConversationResult> AskAsync(string question, CancellationToken cancellationToken = default);
}