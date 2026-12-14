namespace Maroon1.Agent.Tests;

public class AgentContextPromptTests
{
    [Fact]
    public void BuildRecapRequest_includes_older_transcript()
    {
        var prompt = AgentContextPrompt.BuildRecapRequest(
        [
            new AgentHistoryLine(AgentContextPrompt.SubscriberRole, "I like tea"),
            new AgentHistoryLine(AgentContextPrompt.AgentRole, "Noted"),
        ]);

        Assert.Contains("Summarize", prompt, StringComparison.Ordinal);
        Assert.Contains("Subscriber: I like tea", prompt, StringComparison.Ordinal);
        Assert.Contains("Agent: Noted", prompt, StringComparison.Ordinal);
    }

    [Fact]
    public void BuildUserTurn_includes_recap_and_recent_window()
    {
        var prompt = AgentContextPrompt.BuildUserTurn(
            "They prefer tea.",
            [
                new AgentHistoryLine(AgentContextPrompt.SubscriberRole, "What about now?"),
            ]);

        Assert.Contains("[Recap of earlier messages]", prompt, StringComparison.Ordinal);
        Assert.Contains("They prefer tea.", prompt, StringComparison.Ordinal);
        Assert.Contains("[Recent messages]", prompt, StringComparison.Ordinal);
        Assert.Contains("Subscriber: What about now?", prompt, StringComparison.Ordinal);
        Assert.Contains("SMS", prompt, StringComparison.Ordinal);
    }
}
