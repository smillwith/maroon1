using Azure.Identity;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Configuration.AzureAppConfiguration;

namespace Maroon1.Configuration;

public static class Maroon1ConfigurationExtensions
{
    public const string DevelopSettingsFileName = "appsettings.develop.json";

    /// <summary>
    /// Label used in App Configuration for staging-specific key-values. Unlabeled keys are always loaded too.
    /// </summary>
    public const string StagingAppConfigurationLabel = "staging";

    /// <summary>
    /// Loads optional local develop settings, then Azure App Configuration when an endpoint is configured.
    /// Key-values with no label and with label <see cref="StagingAppConfigurationLabel"/> are both included;
    /// if the same key exists under both, the staging label wins.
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

        try
        {
            var credential = new DefaultAzureCredential();
            configuration.AddAzureAppConfiguration(options =>
            {
                options
                    .Connect(new Uri(endpoint), credential)
                    .ConfigureKeyVault(keyVault => keyVault.SetCredential(credential))
                    .Select(KeyFilter.Any, LabelFilter.Null)
                    .Select(KeyFilter.Any, StagingAppConfigurationLabel);
            }, optional: true);
        }
        catch (Exception ex)
        {
            // Isolated Functions indexes HTTP routes (including OPTIONS) only after the worker starts.
            Console.Error.WriteLine($"Azure App Configuration skipped: {ex.Message}");
        }

        return configuration;
    }
}