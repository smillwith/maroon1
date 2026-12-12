using System.Text.Json;
using Maroon1.Api.Models;
using Maroon1.Api.Stores;
using Maroon1.Api.Twilio;

namespace Maroon1.Api.Webhooks;

public sealed class IncomingSmsWebhookHandler
{
    private const string EmptyTwiml = "<Response></Response>";

    private readonly ITwilioRequestValidator _validator;
    private readonly IIncomingSmsLogStore _logStore;
    private readonly ILogger<IncomingSmsWebhookHandler> _logger;

    public IncomingSmsWebhookHandler(
        ITwilioRequestValidator validator,
        IIncomingSmsLogStore logStore,
        ILogger<IncomingSmsWebhookHandler> logger)
    {
        _validator = validator;
        _logStore = logStore;
        _logger = logger;
    }

    public async Task<IResult> HandleAsync(HttpRequest request, CancellationToken cancellationToken)
    {
        IFormCollection form;
        try
        {
            form = await request.ReadFormAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to read inbound SMS form");
            return Results.BadRequest();
        }

        var parameters = form.Keys
            .Where(key => key is not null)
            .ToDictionary(key => key!, key => form[key].ToString(), StringComparer.Ordinal);

        if (!_validator.Validate(request, parameters))
        {
            _logger.LogWarning("Twilio signature validation failed for inbound SMS");
            return Results.StatusCode(StatusCodes.Status403Forbidden);
        }

        var messageSid = form["MessageSid"].ToString();
        if (string.IsNullOrEmpty(messageSid))
        {
            _logger.LogWarning("Inbound SMS missing MessageSid");
            return Results.BadRequest();
        }

        var from = form["From"].ToString();
        var to = form["To"].ToString();

        _logger.LogInformation(
            "Inbound SMS received MessageSid={MessageSid} From={From} To={To}",
            messageSid,
            from,
            to);

        var rawJson = JsonSerializer.Serialize(parameters);

        var log = new IncomingSmsLog
        {
            MessageSid = messageSid,
            AccountSid = NullIfEmpty(form["AccountSid"].ToString()),
            From = NullIfEmpty(from),
            To = NullIfEmpty(to),
            Body = NullIfEmpty(form["Body"].ToString()),
            NumMedia = ParseNumMedia(form["NumMedia"].ToString()),
            RawFormJson = rawJson,
            ReceivedAtUtc = DateTime.UtcNow,
        };

        try
        {
            var id = await _logStore.InsertAsync(log, cancellationToken).ConfigureAwait(false);
            _logger.LogInformation("Inbound SMS logged Id={Id} MessageSid={MessageSid}", id, messageSid);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to persist inbound SMS MessageSid={MessageSid}", messageSid);
            return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
        }

        return Results.Content(EmptyTwiml, "application/xml", statusCode: StatusCodes.Status200OK);
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private static int? ParseNumMedia(string value) =>
        int.TryParse(value, out var n) ? n : null;
}