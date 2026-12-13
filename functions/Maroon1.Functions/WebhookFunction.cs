using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;

namespace Maroon1.Functions;

public class WebhookFunction
{
    [Function("Webhook")]
    public IActionResult Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "webhook")] HttpRequest req)
    {
        return new OkObjectResult(new
        {
            status = "received",
            service = "maroon1",
            description = "Twilio webhook stub (foundation)",
        });
    }
}