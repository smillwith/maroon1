using Microsoft.Data.SqlClient;

namespace Maroon1.Persistence;

public interface ISqlConnectionFactory
{
    bool IsConfigured { get; }

    SqlConnection CreateConnection();
}