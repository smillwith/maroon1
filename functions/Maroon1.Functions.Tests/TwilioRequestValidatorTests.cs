using Maroon1.Functions.Twilio;

namespace Maroon1.Functions.Tests;

public class TwilioRequestValidatorTests
{
    [Fact]
    public void IsValid_accepts_matching_signature()
    {
        const string token = "auth-token";
        const string url = "https://func.example/api/webhook";
        var parameters = new Dictionary<string, string>
        {
            ["Body"] = "hello",
            ["From"] = "+15555550100",
            ["MessageSid"] = "SM123",
        };

        var signature = TwilioRequestValidator.ComputeSignature(token, url, parameters);

        Assert.True(TwilioRequestValidator.IsValid(token, url, parameters, signature));
    }

    [Fact]
    public void IsValid_rejects_tampered_body()
    {
        const string token = "auth-token";
        const string url = "https://func.example/api/webhook";
        var parameters = new Dictionary<string, string>
        {
            ["Body"] = "hello",
            ["From"] = "+15555550100",
            ["MessageSid"] = "SM123",
        };
        var signature = TwilioRequestValidator.ComputeSignature(token, url, parameters);
        parameters["Body"] = "goodbye";

        Assert.False(TwilioRequestValidator.IsValid(token, url, parameters, signature));
    }
}
