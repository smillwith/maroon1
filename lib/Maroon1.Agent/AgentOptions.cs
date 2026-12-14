namespace Maroon1.Agent;

public sealed class AgentOptions
{
    public const string SectionName = "Agent";

    /// <summary>
    /// Foundry project endpoint for <see cref="Azure.AI.Projects.AIProjectClient"/>.
    /// Example: https://foundry-chat-staging.services.ai.azure.com/api/projects/rg-maroon1-staging-proj
    /// </summary>
    public string ProjectEndpoint { get; set; } = "TBD";

    /// <summary>
    /// Foundry agent <strong>name</strong> (as in the Foundry portal), not a legacy Assistants <c>assistant_id</c>.
    /// </summary>
    public string AgentName { get; set; } = "TBD";

    /// <summary>
    /// Legacy config key; used when <see cref="ProjectEndpoint"/> is <c>TBD</c>.
    /// </summary>
    public string ServiceHost { get; set; } = "TBD";

    /// <summary>
    /// Legacy config key; used when <see cref="AgentName"/> is <c>TBD</c>.
    /// </summary>
    public string AgentId { get; set; } = "TBD";

    public int TimeoutSeconds { get; set; } = 120;

    public bool IsConfigured =>
        IsSet(ResolvedProjectEndpoint) && IsSet(ResolvedAgentName);

    internal string ResolvedProjectEndpoint =>
        IsSet(ProjectEndpoint) ? ProjectEndpoint : ServiceHost;

    internal string ResolvedAgentName =>
        IsSet(AgentName) ? AgentName : AgentId;

    private static bool IsSet(string value) =>
        !string.IsNullOrWhiteSpace(value)
        && !string.Equals(value, "TBD", StringComparison.OrdinalIgnoreCase);
}