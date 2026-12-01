using Npgsql;

namespace StrayPetsAdoption.Web.Data;

/// <summary>Finds the PostgreSQL connection string for this environment.</summary>
public static class DatabaseConnection
{
    private const string UrlVariable = "DATABASE_URL";

    /// <summary>
    /// ConnectionStrings:DefaultConnection wins. Hosting platforms usually provide DATABASE_URL instead; it is read
    /// only in Production, so a variable left on a developer's machine cannot point the app at another database.
    /// </summary>
    public static string Resolve(IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("DefaultConnection");
        if (!string.IsNullOrWhiteSpace(connectionString))
        {
            return connectionString;
        }

        var url = configuration[UrlVariable];
        if (environment.IsProduction() && !string.IsNullOrWhiteSpace(url))
        {
            return FromUrl(url);
        }

        throw new InvalidOperationException(
            $"The database is not configured. Set ConnectionStrings:DefaultConnection or, in Production, {UrlVariable}.");
    }

    /// <summary>Converts postgresql://user:password@host:port/database?sslmode=require. The URL is a secret: never log it.</summary>
    public static string FromUrl(string url)
    {
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)
            || uri.Scheme is not ("postgres" or "postgresql")
            || uri.Host.Length == 0
            || uri.UserInfo.Length == 0
            || uri.AbsolutePath.Length < 2)
        {
            throw new InvalidOperationException(
                $"{UrlVariable} must look like postgresql://user:password@host:port/database.");
        }

        var credentials = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.DnsSafeHost,
            Port = uri.Port > 0 ? uri.Port : NpgsqlConnection.DefaultPort,
            Database = Uri.UnescapeDataString(uri.AbsolutePath[1..]),
            Username = Uri.UnescapeDataString(credentials[0]),
            Password = credentials.Length == 2 ? Uri.UnescapeDataString(credentials[1]) : null,
        };

        var query = System.Web.HttpUtility.ParseQueryString(uri.Query);
        if (query["sslmode"] is { Length: > 0 } sslMode)
        {
            builder.SslMode = sslMode.ToLowerInvariant() switch
            {
                "disable" => SslMode.Disable,
                "allow" => SslMode.Allow,
                "prefer" => SslMode.Prefer,
                "require" => SslMode.Require,
                "verify-ca" => SslMode.VerifyCA,
                "verify-full" => SslMode.VerifyFull,
                _ => throw new InvalidOperationException($"{UrlVariable} has an unknown sslmode."),
            };
        }

        return builder.ConnectionString;
    }
}
