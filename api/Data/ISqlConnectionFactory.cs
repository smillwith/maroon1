using System.Data;

namespace Maroon1.Api.Data;

public interface ISqlConnectionFactory
{
    bool IsConfigured { get; }

    IDbConnection CreateConnection();
}