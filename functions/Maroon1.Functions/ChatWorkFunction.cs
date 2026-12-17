using Maroon1.Functions.Chat;
using Microsoft.Azure.Functions.Worker;
using Microsoft.Extensions.Logging;

namespace Maroon1.Functions;

public class ChatWorkFunction(ChatWorkProcessor processor, ILogger<ChatWorkFunction> logger)
{
    [Function("ChatProcessWork")]
    public async Task Run(
        [TimerTrigger("0 */5 * * * *")] TimerInfo timer,
        CancellationToken cancellationToken)
    {
        logger.LogInformation(
            "Chat work timer fired. IsPastDue={IsPastDue}",
            timer.IsPastDue);
        var processed = await processor.ProcessBatchAsync(ChatWorkProcessor.DefaultBatchSize, cancellationToken);
        logger.LogInformation("Chat work timer finished. Processed={Processed}", processed);
    }
}
