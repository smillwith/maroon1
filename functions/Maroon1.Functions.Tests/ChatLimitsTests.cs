using Maroon1.Functions.Chat;
using Maroon1.Functions;
using Maroon1.Persistence;

namespace Maroon1.Functions.Tests;

public class ChatLimitsTests
{
    [Fact]
    public void Rejects_empty_and_over_max_length()
    {
        Assert.False(ChatLimits.TryNormalizeBody("  ", out _, out _));
        Assert.False(ChatLimits.TryNormalizeBody(new string('a', ChatLimits.MaxMessageLength + 1), out _, out var tooLong));
        Assert.Contains("1000", tooLong, StringComparison.Ordinal);
        Assert.True(ChatLimits.TryNormalizeBody("  hi  ", out var text, out _));
        Assert.Equal("hi", text);
    }

    [Fact]
    public void Map_assigns_user_and_agent_roles()
    {
        var mapped = ChatFunction.Map(
        [
            new Message { Id = Guid.NewGuid(), Direction = nameof(MessageDirection.Inbound), Channel = "Web", Body = "u", CreatedAt = DateTime.UtcNow },
            new Message { Id = Guid.NewGuid(), Direction = nameof(MessageDirection.Outbound), Channel = "Sms", Body = "a", CreatedAt = DateTime.UtcNow },
        ]);

        Assert.Equal("user", mapped[0].Role);
        Assert.Equal("agent", mapped[1].Role);
    }
}
