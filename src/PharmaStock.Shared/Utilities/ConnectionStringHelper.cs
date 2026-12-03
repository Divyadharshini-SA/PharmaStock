using Microsoft.Extensions.Configuration;

namespace PharmaStock.Shared.Utilities;

/// <summary>
/// Resolves MySQL connection strings from configuration, User Secrets, or environment variables
/// without ever hardcoding credentials in source control.
/// </summary>
public static class ConnectionStringHelper
{
    public static string ResolveMySqlConnectionString(
        IConfiguration configuration,
        string connectionStringName,
        string defaultDatabase)
    {
        var baseConn = configuration.GetConnectionString(connectionStringName);
        if (string.IsNullOrWhiteSpace(baseConn))
        {
            baseConn = $"Server=127.0.0.1;Port=3306;Database={defaultDatabase};";
        }

        var user = configuration["MySql:User"]
            ?? Environment.GetEnvironmentVariable("PHARMASTOCK_MYSQL_USER");
        var password = configuration["MySql:Password"]
            ?? Environment.GetEnvironmentVariable("PHARMASTOCK_MYSQL_PASSWORD");

        var parts = new List<string> { baseConn.TrimEnd(';') };

        if (!string.IsNullOrWhiteSpace(user) &&
            !baseConn.Contains("User", StringComparison.OrdinalIgnoreCase) &&
            !baseConn.Contains("Uid", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add($"User ID={user}");
        }

        if (!string.IsNullOrWhiteSpace(password) &&
            !baseConn.Contains("Password", StringComparison.OrdinalIgnoreCase) &&
            !baseConn.Contains("Pwd", StringComparison.OrdinalIgnoreCase))
        {
            parts.Add($"Password={password}");
        }

        return string.Join(";", parts) + ";";
    }
}
