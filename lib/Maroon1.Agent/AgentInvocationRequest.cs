namespace Maroon1.Agent;

public sealed record AgentInvocationRequest(
    string InputText,
    string? FoundryConversationId = null,
    string? PreviousResponseId = null,
    string? FoundryAgentName = null);
