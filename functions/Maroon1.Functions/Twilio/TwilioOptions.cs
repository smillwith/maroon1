namespace Maroon1.Functions.Twilio;

public sealed class TwilioOptions
{
    public const string SectionName = "Twilio";

    public string AccountSid { get; set; } = "";

    public string AuthToken { get; set; } = "";

    public string FromNumber { get; set; } = "";

    public string MessagingServiceSid { get; set; } = "";

    /// <summary>
    /// Public HTTPS origin Twilio posts to, e.g. https://func-maroon1-stg-....azurewebsites.net
    /// Used for signature validation behind proxies.
    /// </summary>
    public string WebhookBaseUrl { get; set; } = "";

    public string EnrollMessage { get; set; } =
        "This number isn't registered with maroon1. Register on the web app first, then text this number again.";

    public string AgentFailureMessage { get; set; } =
        "Sorry, I couldn't reply just then. Please try again.";

    public bool HasAuthToken => !string.IsNullOrWhiteSpace(AuthToken);

    public bool CanSend =>
        !string.IsNullOrWhiteSpace(AccountSid)
        && !string.IsNullOrWhiteSpace(AuthToken)
        && (!string.IsNullOrWhiteSpace(FromNumber) || !string.IsNullOrWhiteSpace(MessagingServiceSid));
}
