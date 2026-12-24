namespace Maroon1.Persistence;

public static class ChatAgentIds
{
    public const string Default = "default";
}

public sealed class ChatAgent
{
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Description { get; set; } = "";

    public string FoundryAgentName { get; set; } = "";

    public bool IsActive { get; set; }

    public int SortOrder { get; set; }

    public DateTime CreatedAtUtc { get; set; }
}