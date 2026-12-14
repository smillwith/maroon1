using Microsoft.AspNetCore.WebUtilities;

namespace Maroon1.Functions.Twilio;

public static class TwilioFormParser
{
    public static bool LooksLikeTwilio(string? body, string? contentType)
    {
        if (string.IsNullOrWhiteSpace(body))
        {
            return false;
        }

        var isForm = string.IsNullOrWhiteSpace(contentType)
            || contentType.Contains("application/x-www-form-urlencoded", StringComparison.OrdinalIgnoreCase);
        if (!isForm)
        {
            return false;
        }

        var form = Parse(body);
        return form.ContainsKey("MessageSid") && form.ContainsKey("From");
    }

    public static Dictionary<string, string> Parse(string body)
    {
        var parsed = QueryHelpers.ParseQuery(body);
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in parsed)
        {
            result[pair.Key] = pair.Value.ToString();
        }

        return result;
    }
}
