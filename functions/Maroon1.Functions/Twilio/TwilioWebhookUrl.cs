using Microsoft.AspNetCore.Http;

namespace Maroon1.Functions.Twilio;

public static class TwilioWebhookUrl
{
    public static string Resolve(HttpRequest request, TwilioOptions options)
    {
        var pathAndQuery = $"{request.Path}{request.QueryString}";
        if (!string.IsNullOrWhiteSpace(options.WebhookBaseUrl))
        {
            return $"{options.WebhookBaseUrl.TrimEnd('/')}{pathAndQuery}";
        }

        var proto = request.Headers["X-Forwarded-Proto"].FirstOrDefault();
        var host = request.Headers["X-Forwarded-Host"].FirstOrDefault();
        if (!string.IsNullOrWhiteSpace(proto) && !string.IsNullOrWhiteSpace(host))
        {
            return $"{proto}://{host}{pathAndQuery}";
        }

        return $"{request.Scheme}://{request.Host}{pathAndQuery}";
    }
}
