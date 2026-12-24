using Maroon1.Functions.Chat;

namespace Maroon1.Functions.Tests;

public class ChatAgentAvatarUrlsTests
{
    [Theory]
    [InlineData(null, "agent1", "agent1.png", "/agents/agent1.png")]
    [InlineData("  ", "agent2", null, "/agents/agent2.png")]
    [InlineData("/agents", "agent1", "agent1.png", "/agents/agent1.png")]
    [InlineData("https://cdn.example.com/agents/", "agent2", null, "https://cdn.example.com/agents/agent2.png")]
    [InlineData("/agents/", "agent1", " custom.png ", "/agents/custom.png")]
    public void Resolve_combines_location_and_file_name(string location, string id, string? file, string expected) =>
        Assert.Equal(expected, ChatAgentAvatarUrls.Resolve(location, id, file));
}