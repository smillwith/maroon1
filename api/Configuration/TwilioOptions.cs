namespace Maroon1.Api.Configuration;

public sealed class TwilioOptions
{
    public const string SectionName = "Twilio";

    public string? AuthToken { get; set; }

    public string? AccountSid { get; set; }

    public string? WebhookBaseUrl { get; set; }
}