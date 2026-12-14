using Maroon1.Persistence;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Maroon1.Functions;

public class WebhookFunction(
    IWebhookRequestLogRepository requestLogRepository,
    ISqlConnectionFactory sqlConnectionFactory,
    ILogger<WebhookFunction> logger)
{
    [Function("Webhook")]
    public async Task<IActionResult> Run(
        [HttpTrigger(AuthorizationLevel.Anonymous, "post", Route = "webhook")] HttpRequest req,
        CancellationToken cancellationToken)
    {
        var correlationId = WebhookRequestMetadata.ResolveCorrelationId(req);
        var (_, logInsert) = await WebhookRequestMetadata.CaptureAsync(req, correlationId, cancellationToken);

        Guid? logId = null;
        string? persistenceError = null;

        if (!sqlConnectionFactory.IsConfigured)
        {
            persistenceError = "sql_not_configured";
            logger.LogWarning(
                "Webhook received but ConnectionStrings:Maroon1 is not configured. CorrelationId={CorrelationId}",
                correlationId);
        }
        else
        {
            try
            {
                logId = await requestLogRepository.InsertAsync(logInsert, cancellationToken);
                logger.LogInformation(
                    "Webhook request logged. LogId={LogId} CorrelationId={CorrelationId}",
                    logId,
                    correlationId);
            }
            catch (Exception ex)
            {
                persistenceError = "sql_insert_failed";
                logger.LogError(
                    ex,
                    "Failed to persist webhook request. CorrelationId={CorrelationId}",
                    correlationId);
            }
        }

        return new OkObjectResult(new
        {
            status = "received",
            service = "maroon1",
            correlationId,
            persisted = logId.HasValue,
            logId,
            persistenceError,
        });
    }
}