using Microsoft.Extensions.DependencyInjection;

namespace Maroon1.Persistence;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMaroon1Persistence(this IServiceCollection services)
    {
        services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        services.AddSingleton<IWebhookRequestLogRepository, WebhookRequestLogRepository>();
        services.AddSingleton<ISubscriberRepository, SubscriberRepository>();
        services.AddSingleton<IConversationRepository, ConversationRepository>();
        services.AddSingleton<IMessageRepository, MessageRepository>();
        services.AddSingleton<IAgentRequestLogRepository, AgentRequestLogRepository>();
        services.AddSingleton<IChatWorkItemRepository, ChatWorkItemRepository>();
        services.AddSingleton<IChatStore, ChatStore>();
        return services;
    }

    public static IServiceCollection AddMaroon1DatabaseMigrations(this IServiceCollection services)
    {
        services.AddSingleton<ISqlScriptProvider, EmbeddedSqlScriptProvider>();
        services.AddSingleton<DatabaseSchemaMigrator>();
        services.AddHostedService<DatabaseMigrationHostedService>();
        return services;
    }
}