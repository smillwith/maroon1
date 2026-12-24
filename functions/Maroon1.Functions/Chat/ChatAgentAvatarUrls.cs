namespace Maroon1.Functions.Chat;

public static class ChatAgentAvatarUrls
{
    public static string Resolve(string? agentSchemaLocation, string agentId, string? avatarFileName)
    {
        var basePath = string.IsNullOrWhiteSpace(agentSchemaLocation)
            ? ChatOptions.DefaultAgentSchemaLocation
            : agentSchemaLocation.Trim().TrimEnd('/');

        var fileName = !string.IsNullOrWhiteSpace(avatarFileName)
            ? avatarFileName.Trim()
            : $"{agentId.Trim()}.png";

        return $"{basePath}/{fileName}";
    }
}