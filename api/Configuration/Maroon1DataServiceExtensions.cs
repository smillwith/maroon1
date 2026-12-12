using Maroon1.Api.Data;
using Maroon1.Api.Stores;
using Maroon1.Api.Twilio;
using Maroon1.Api.Webhooks;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace Maroon1.Api.Configuration;

public static class Maroon1DataServiceExtensions
{
    public static WebApplicationBuilder AddMaroon1DataServices(this WebApplicationBuilder builder)
    {
        builder.Services.Configure<TwilioOptions>(builder.Configuration.GetSection(TwilioOptions.SectionName));
        builder.Services.AddSingleton<ISqlConnectionFactory, SqlConnectionFactory>();
        builder.Services.AddScoped<IIncomingSmsLogStore, IncomingSmsLogStore>();
        builder.Services.AddScoped<SubscriptionStore>();
        builder.Services.AddSingleton<ITwilioRequestValidator, TwilioRequestValidator>();
        builder.Services.AddScoped<IncomingSmsWebhookHandler>();

        var connectionString = builder.Configuration.GetConnectionString("Maroon1");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            builder.Services.AddHealthChecks()
                .AddSqlServer(
                    connectionString,
                    name: "maroon1-sql",
                    failureStatus: HealthStatus.Unhealthy,
                    tags: ["ready"]);
        }

        return builder;
    }
}