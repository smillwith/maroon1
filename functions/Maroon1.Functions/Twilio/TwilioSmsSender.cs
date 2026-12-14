using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Maroon1.Functions.Twilio;

public sealed class TwilioSmsSender(
    HttpClient httpClient,
    IOptions<TwilioOptions> options,
    ILogger<TwilioSmsSender> logger) : ISmsSender
{
    private readonly TwilioOptions _options = options.Value;

    public bool CanSend => _options.CanSend;

    public async Task<string?> SendAsync(string toE164, string body, CancellationToken cancellationToken = default)
    {
        if (!CanSend)
        {
            throw new InvalidOperationException("Twilio outbound SMS is not configured.");
        }

        var url = $"https://api.twilio.com/2010-04-01/Accounts/{_options.AccountSid}/Messages.json";
        using var request = new HttpRequestMessage(HttpMethod.Post, url);
        var token = Convert.ToBase64String(Encoding.ASCII.GetBytes($"{_options.AccountSid}:{_options.AuthToken}"));
        request.Headers.Authorization = new AuthenticationHeaderValue("Basic", token);

        var fields = new List<KeyValuePair<string, string>>
        {
            new("To", toE164),
            new("Body", body),
        };
        if (!string.IsNullOrWhiteSpace(_options.MessagingServiceSid))
        {
            fields.Add(new("MessagingServiceSid", _options.MessagingServiceSid));
        }
        else
        {
            fields.Add(new("From", _options.FromNumber));
        }

        request.Content = new FormUrlEncodedContent(fields);

        using var response = await httpClient.SendAsync(request, cancellationToken);
        var payload = await response.Content.ReadAsStringAsync(cancellationToken);
        if (!response.IsSuccessStatusCode)
        {
            logger.LogError(
                "Twilio Messages API failed. Status={Status} Body={Body}",
                (int)response.StatusCode,
                payload);
            throw new InvalidOperationException($"Twilio Messages API returned {(int)response.StatusCode}.");
        }

        try
        {
            using var doc = JsonDocument.Parse(payload);
            if (doc.RootElement.TryGetProperty("sid", out var sid) && sid.ValueKind == JsonValueKind.String)
            {
                return sid.GetString();
            }
        }
        catch (JsonException ex)
        {
            logger.LogWarning(ex, "Twilio send succeeded but the response JSON could not be parsed.");
        }

        return null;
    }
}
