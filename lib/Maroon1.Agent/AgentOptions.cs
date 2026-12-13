namespace Maroon1.Agent;

public sealed class AgentOptions
{
    public const string SectionName = "Agent";

    /// <summary>
    /// Foundry / Azure OpenAI base URL for Agents (threads) API, without a trailing slash.
    /// Example: https://foundry-chat-staging.cognitiveservices.azure.com/openai/v1
    /// </summary>
    public string ServiceHost { get; set; } = "TBD";

    /// <summary>
    /// Foundry agent id (Assistants wire protocol <c>assistant_id</c>).
    /// </summary>
    public string AgentId { get; set; } = "TBD";

    /// <summary>
    /// Optional per-run model override (<c>model</c> on thread/run).
    /// </summary>
    public string Model { get; set; } = "TBD";

    /// <summary>
    /// Optional per-run instructions override.
    /// </summary>
    public string Instructions { get; set; } = "TBD";

    /// <summary>
    /// Optional API key. When empty, requests use <see cref="Azure.Identity.DefaultAzureCredential"/>.
    /// </summary>
    public string? ApiKey { get; set; }

    public int TimeoutSeconds { get; set; } = 120;

    public int PollIntervalMilliseconds { get; set; } = 500;

    public bool IsConfigured =>
        IsSet(ServiceHost) && IsSet(AgentId);

    internal bool HasModelOverride => IsSet(Model);

    internal bool HasInstructionsOverride => IsSet(Instructions);

    private static bool IsSet(string value) =>
        !string.IsNullOrWhiteSpace(value)
        && !string.Equals(value, "TBD", StringComparison.OrdinalIgnoreCase);
}