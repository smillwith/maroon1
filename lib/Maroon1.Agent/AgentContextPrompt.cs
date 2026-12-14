using System.Text;

namespace Maroon1.Agent;

public static class AgentContextPrompt
{
    public const string SubscriberRole = "Subscriber";
    public const string AgentRole = "Agent";

    public static string BuildRecapRequest(IReadOnlyList<AgentHistoryLine> olderMessages)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Summarize the following conversation so another model turn can continue it.");
        builder.AppendLine("Keep names, decisions, and open questions. Do not greet the Subscriber.");
        builder.AppendLine();
        AppendTranscript(builder, olderMessages);
        return builder.ToString().TrimEnd();
    }

    public static string BuildUserTurn(string? recap, IReadOnlyList<AgentHistoryLine> recentMessages)
    {
        var builder = new StringBuilder();
        builder.AppendLine("Continue this conversation with the Subscriber. Reply to their latest message.");
        builder.AppendLine("Keep the reply suitable for SMS (short, plain text).");
        builder.AppendLine();

        if (!string.IsNullOrWhiteSpace(recap))
        {
            builder.AppendLine("[Recap of earlier messages]");
            builder.AppendLine(recap.Trim());
            builder.AppendLine();
        }

        builder.AppendLine("[Recent messages]");
        AppendTranscript(builder, recentMessages);
        return builder.ToString().TrimEnd();
    }

    private static void AppendTranscript(StringBuilder builder, IReadOnlyList<AgentHistoryLine> lines)
    {
        foreach (var line in lines)
        {
            var role = string.IsNullOrWhiteSpace(line.Role) ? "Unknown" : line.Role.Trim();
            builder.Append(role).Append(": ").AppendLine(line.Body);
        }
    }
}
