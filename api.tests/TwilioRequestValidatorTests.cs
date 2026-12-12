using System.Collections.Specialized;
using System.Security.Cryptography;
using System.Text;
using Maroon1.Api.Configuration;
using Maroon1.Api.Twilio;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using Twilio.Security;

namespace Maroon1.Api.Tests;

public class TwilioRequestValidatorTests
{
    [Fact]
    public void Validate_matches_Twilio_RequestValidator_for_hmac_signature()
    {
        const string authToken = "test-auth-token";
        const string url = "https://example.com/webhooks/twilio/sms/incoming";
        var parameters = new Dictionary<string, string>
        {
            ["Body"] = "Hello",
            ["From"] = "+15005550006",
        };

        var signature = ComputeTwilioSignature(authToken, url, parameters);
        var twilioParameters = ToNameValueCollection(parameters);
        Assert.True(new RequestValidator(authToken).Validate(url, twilioParameters, signature));

        var options = Options.Create(new TwilioOptions { AuthToken = authToken });
        var validator = new TwilioRequestValidator(options);

        var context = new DefaultHttpContext();
        context.Request.Scheme = "https";
        context.Request.Host = new HostString("example.com");
        context.Request.Path = "/webhooks/twilio/sms/incoming";
        context.Request.Headers["X-Twilio-Signature"] = signature;

        Assert.True(validator.Validate(context.Request, parameters));
    }

    [Fact]
    public void Validate_uses_webhook_base_url_when_configured()
    {
        const string authToken = "test-auth-token";
        var parameters = new Dictionary<string, string> { ["Body"] = "Hi" };
        const string publicUrl = "https://public.example.com/webhooks/twilio/sms/incoming";
        var signature = ComputeTwilioSignature(authToken, publicUrl, parameters);

        var options = Options.Create(new TwilioOptions
        {
            AuthToken = authToken,
            WebhookBaseUrl = "https://public.example.com",
        });
        var validator = new TwilioRequestValidator(options);

        var context = new DefaultHttpContext();
        context.Request.Scheme = "http";
        context.Request.Host = new HostString("internal");
        context.Request.Path = "/webhooks/twilio/sms/incoming";
        context.Request.Headers["X-Twilio-Signature"] = signature;

        Assert.True(validator.Validate(context.Request, parameters));
    }

    [Fact]
    public void Validate_returns_true_when_auth_token_not_configured()
    {
        var options = Options.Create(new TwilioOptions());
        var validator = new TwilioRequestValidator(options);
        var context = new DefaultHttpContext();

        Assert.False(validator.IsValidationEnabled);
        Assert.True(validator.Validate(context.Request, new Dictionary<string, string>()));
    }

    [Fact]
    public void Validate_returns_false_when_signature_missing()
    {
        var options = Options.Create(new TwilioOptions { AuthToken = "12345" });
        var validator = new TwilioRequestValidator(options);
        var context = new DefaultHttpContext();

        Assert.False(validator.Validate(context.Request, new Dictionary<string, string> { ["Body"] = "hi" }));
    }

    private static string ComputeTwilioSignature(
        string authToken,
        string url,
        IReadOnlyDictionary<string, string> parameters)
    {
        var builder = new StringBuilder(url);
        foreach (var key in parameters.Keys.OrderBy(static k => k, StringComparer.Ordinal))
        {
            builder.Append(key);
            builder.Append(parameters[key]);
        }

        var encoding = new UTF8Encoding();
        using var hmac = new HMACSHA1(encoding.GetBytes(authToken));
        var hash = hmac.ComputeHash(encoding.GetBytes(builder.ToString()));
        return Convert.ToBase64String(hash);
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
}