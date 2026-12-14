namespace Maroon1.Agent;

public sealed record AgentInvocationResult(
    string FoundryConversationId,
    string? ResponseId,
    string ResponseStatus,
    string? OutputText,
    string? RawResponse);
