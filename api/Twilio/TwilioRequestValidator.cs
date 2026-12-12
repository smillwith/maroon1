using System.Collections.Specialized;
using Maroon1.Api.Configuration;
using Microsoft.Extensions.Options;
using Twilio.Security;

namespace Maroon1.Api.Twilio;

public sealed class TwilioRequestValidator : ITwilioRequestValidator
{
    private readonly TwilioOptions _options;

    public TwilioRequestValidator(IOptions<TwilioOptions> options)
    {
        _options = options.Value;
    }

    public bool IsValidationEnabled => !string.IsNullOrWhiteSpace(_options.AuthToken);

    public bool Validate(HttpRequest request, IReadOnlyDictionary<string, string> formParameters)
    {
        if (!IsValidationEnabled)
        {
            return true;
        }

        var signature = request.Headers["X-Twilio-Signature"].ToString();
        if (string.IsNullOrEmpty(signature))
        {
            return false;
        }

        var url = BuildValidationUrl(request);
        var validator = new RequestValidator(_options.AuthToken!);
        var formCollection = ToNameValueCollection(formParameters);
        return validator.Validate(url, formCollection, signature);
    }

    private static NameValueCollection ToNameValueCollection(IReadOnlyDictionary<string, string> parameters)
    {
        var collection = new NameValueCollection();
        foreach (var (key, value) in parameters)
        {
            collection[key] = value;
        }

        return collection;
    }

    private string BuildValidationUrl(HttpRequest request)
    {
        if (string.IsNullOrWhiteSpace(_options.WebhookBaseUrl))
        {
            return $"{request.Scheme}://{request.Host}{request.PathBase}{request.Path}{request.QueryString}";
        }

        var baseUrl = _options.WebhookBaseUrl.TrimEnd('/');
        return $"{baseUrl}{request.PathBase}{request.Path}{request.QueryString}";
    }
}