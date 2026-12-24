namespace Maroon1.Functions.Chat;

public static class ChatLimits
{
    public const int MaxMessageLength = 1000;

    public static bool TryNormalizeBody(string? body, out string text, out string? error)
    {
        text = body?.Trim() ?? "";
        error = null;
        if (text.Length == 0)
        {
            error = "Message body is required.";
            return false;
        }

        if (text.Length > MaxMessageLength)
        {
            error = $"Message must be at most {MaxMessageLength} characters.";
            return false;
        }

        return true;
    }
}

public sealed class ChatSendRequest
{
    public string? Body { get; set; }

    public string? ChatAgentId { get; set; }
}

public sealed class ChatActiveAgentRequest
{
    public string? ChatAgentId { get; set; }
}

public sealed class ChatActiveAgentResponse
{
    public string LastChatAgentId { get; set; } = "";
}

public sealed class ChatAgentDto
{
    public string Id { get; set; } = "";

    public string DisplayName { get; set; } = "";

    public string Description { get; set; } = "";

    public string? AvatarUrl { get; set; }
}

public sealed class ChatAgentsResponse
{
    public IReadOnlyList<ChatAgentDto> Agents { get; set; } = [];
}

public sealed class ChatMessageDto
{
    public Guid Id { get; set; }

    public string Role { get; set; } = "";

    public string Channel { get; set; } = "";

    public string Body { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}

public sealed class ChatMessagesResponse
{
    public IReadOnlyList<ChatMessageDto> Messages { get; set; } = [];

    public string? AgentStatus { get; set; }

    public string? ChatAgentId { get; set; }
}
