using System.Security.Cryptography;
using System.Text;

namespace Maroon1.Functions.Twilio;

public static class TwilioRequestValidator
{
    public static string ComputeSignature(string authToken, string url, IEnumerable<KeyValuePair<string, string>> parameters)
    {
        var payload = new StringBuilder(url);
        foreach (var pair in parameters.OrderBy(p => p.Key, StringComparer.Ordinal))
        {
            payload.Append(pair.Key).Append(pair.Value);
        }

        var key = Encoding.UTF8.GetBytes(authToken);
        var data = Encoding.UTF8.GetBytes(payload.ToString());
        var hash = HMACSHA1.HashData(key, data);
        return Convert.ToBase64String(hash);
    }

    public static bool IsValid(
        string authToken,
        string url,
        IEnumerable<KeyValuePair<string, string>> parameters,
        string? signature)
    {
        if (string.IsNullOrWhiteSpace(signature))
        {
            return false;
        }

        var expected = ComputeSignature(authToken, url, parameters);
        var expectedBytes = Encoding.UTF8.GetBytes(expected);
        var actualBytes = Encoding.UTF8.GetBytes(signature.Trim());
        if (expectedBytes.Length != actualBytes.Length)
        {
            return false;
        }

        return CryptographicOperations.FixedTimeEquals(expectedBytes, actualBytes);
    }
}
