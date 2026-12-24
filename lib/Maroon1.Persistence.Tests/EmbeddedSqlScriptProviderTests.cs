namespace Maroon1.Persistence.Tests;

public class EmbeddedSqlScriptProviderTests
{
    [Fact]
    public void GetScripts_returns_numbered_scripts_in_ordinal_name_order()
    {
        var scripts = new EmbeddedSqlScriptProvider().GetScripts();
        var names = scripts.Select(s => s.Name).ToArray();

        Assert.Equal(
            [
                "000_create_schema_scripts.sql",
                "001_create_webhook_request_logs.sql",
                "002_create_subscribers.sql",
                "003_create_conversations.sql",
                "004_create_messages.sql",
                "005_create_agent_request_logs.sql",
                "006_multi_chat_agents.sql",
                "007_chat_agent_avatars.sql",
                "008_subscriber_message_protection_key.sql",
                "009_update_chat_agents.sql",
            ],
            names);

        Assert.Equal(names.OrderBy(n => n, StringComparer.Ordinal), names);
        Assert.All(scripts, s => Assert.False(string.IsNullOrWhiteSpace(s.Body)));
    }
}
