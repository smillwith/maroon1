using Azure.Identity;
using Microsoft.Extensions.Configuration.AzureAppConfiguration;

namespace Maroon1.Api.Configuration;

public static class Maroon1ConfigurationExtensions
{
    public const string DevelopSettingsFileName = "appsettings.develop.json";

    /// <summary>
    /// Loads optional local develop settings, then Azure App Configuration when an endpoint is configured.
    /// Keys, connection strings, and third-party secrets are expected to live in App Configuration (often via Key Vault references).
    /// </summary>
    public static WebApplicationBuilder AddMaroon1Configuration(this WebApplicationBuilder builder)
    {
        builder.Configuration.AddJsonFile(DevelopSettingsFileName, optional: true, reloadOnChange: true);

        var endpoint = builder.Configuration["AzureAppConfiguration:Endpoint"];
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return builder;
        }

        var credential = new DefaultAzureCredential();
        builder.Configuration.AddAzureAppConfiguration(options =>
        {
            options
                .Connect(new Uri(endpoint), credential)
                .ConfigureKeyVault(keyVault => keyVault.SetCredential(credential));
        });

        return builder;
    }
}