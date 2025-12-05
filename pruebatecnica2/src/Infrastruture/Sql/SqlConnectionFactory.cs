using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Configuration;

// El namespace debe ser genérico para la capa, no atado al nombre del proyecto principal
namespace Infrastructure.Sql;

public class SqlConnectionFactory(IConfiguration configuration)
{
    public SqlConnection CreateConnection() =>
        new SqlConnection(configuration.GetConnectionString("DefaultConnection"));
}