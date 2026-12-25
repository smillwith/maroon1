namespace Maroon1.Functions.Chat;

public sealed class ChatOptions
{
    public const string SectionName = "Chat";

    /// <summary>Site-relative path served by the web SPA (<c>web/public/agents</c>).</summary>
    public const string DefaultAgentSchemaLocation = "/agents";

    /// <summary>
    /// Optional override when avatars are not on the SPA host (e.g. blob/CDN URL). Trailing slashes are ignored.
    /// When empty, <see cref="DefaultAgentSchemaLocation"/> is used.
    /// </summary>
    public string AgentSchemaLocation { get; set; } = "";

    /// <summary>Storage queue for async web agent turns. Defaults to <see cref="ChatAgentTurnQueues.DefaultQueueName"/>.</summary>
    public string AgentTurnQueueName { get; set; } = ChatAgentTurnQueues.DefaultQueueName;
}