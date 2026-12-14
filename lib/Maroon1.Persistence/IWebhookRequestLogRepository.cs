namespace Maroon1.Persistence;

public interface IWebhookRequestLogRepository
{
    Task<Guid> InsertAsync(WebhookRequestLogInsert log, CancellationToken cancellationToken = default);
}