namespace Maroon1.Api.Twilio;

public interface ITwilioRequestValidator
{
    bool IsValidationEnabled { get; }

    bool Validate(HttpRequest request, IReadOnlyDictionary<string, string> formParameters);
}