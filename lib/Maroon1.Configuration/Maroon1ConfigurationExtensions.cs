using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.AzureAppConfiguration;

namespace Maroon1.Configuration;

public static class Maroon1ConfigurationExtensions
{
    public const string DevelopSettingsFileName = "appsettings.develop.json";

    /// <summary>
    /// Loads optional local develop settings, then Azure App Configuration when an endpoint is configured.
    /// Keys, connection strings, and third-party secrets are expected to live in App Configuration (often via Key Vault references).
    /// </summary>
    public static IConfigurationBuilder AddMaroon1Configuration(this IConfigurationBuilder configuration)
    {
        configuration.AddJsonFile(DevelopSettingsFileName, optional: true, reloadOnChange: true);

        var built = configuration.Build();
        var endpoint = built["AzureAppConfiguration:Endpoint"];
        if (string.IsNullOrWhiteSpace(endpoint))
        {
            return configuration;
        }

        var label = built["AzureAppConfiguration:Label"];
        var credential = new DefaultAzureCredential();
        configuration.AddAzureAppConfiguration(options =>
        {
            var chain = options
                .Connect(new Uri(endpoint), credential)
                .ConfigureKeyVault(keyVault => keyVault.SetCredential(credential));

            if (!string.IsNullOrWhiteSpace(label))
            {
                chain.Select(KeyFilter.Any, label);
            }
        });

        return configuration;
    }
}