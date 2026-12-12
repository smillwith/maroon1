using Maroon1.Api.Models;

namespace Maroon1.Api.Stores;

public interface IIncomingSmsLogStore
{
    Task<long> InsertAsync(IncomingSmsLog log, CancellationToken cancellationToken = default);
}