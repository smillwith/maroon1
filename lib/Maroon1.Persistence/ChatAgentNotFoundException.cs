namespace Maroon1.Persistence;

public sealed class ChatAgentNotFoundException(string chatAgentId)
    : Exception($"Chat agent '{chatAgentId}' was not found or is inactive.")
{
    public string ChatAgentId { get; } = chatAgentId;
}