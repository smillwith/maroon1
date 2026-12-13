using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Maroon1.Agent;

public static class ServiceCollectionExtensions
{
    public static IServiceCollection AddMaroon1Agent(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<AgentOptions>(configuration.GetSection(AgentOptions.SectionName));
        services.AddHttpClient<IAgentConversationClient, FoundryAgentConversationClient>();
        return services;
    }
}