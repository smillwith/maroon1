using Maroon1.Api.Webhooks;

namespace Maroon1.Api.Twilio;

public static class TwilioWebhookExtensions
{
    public static IEndpointRouteBuilder MapTwilioWebhooks(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost(
            "/webhooks/twilio/sms/incoming",
            async (HttpRequest request, IncomingSmsWebhookHandler handler, CancellationToken cancellationToken) =>
                await handler.HandleAsync(request, cancellationToken).ConfigureAwait(false))
            .DisableAntiforgery()
            .WithName("TwilioInboundSms");

        return endpoints;
    }
}