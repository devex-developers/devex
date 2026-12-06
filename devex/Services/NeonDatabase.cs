using System.Web;
using Npgsql;

namespace devex.Services;

/// <summary>
/// Lazily-initialized Neon PostgreSQL data source.
/// Prefers DATABASE_URL_POOLED for serverless/container handlers, falling back to DATABASE_URL.
/// Supports standard PostgreSQL URIs (postgresql://...) as well as key-value connection strings.
/// </summary>
public sealed class NeonDatabase : IDisposable
{
    private readonly IConfiguration _configuration;
    private readonly object _lock = new();
    private NpgsqlDataSource? _dataSource;

    public NeonDatabase(IConfiguration configuration)
    {
        _configuration = configuration;
    }

    public NpgsqlDataSource GetDataSource()
    {
        if (_dataSource is not null)
            return _dataSource;

        lock (_lock)
        {
            if (_dataSource is not null)
                return _dataSource;

            var rawConnectionString =
                Environment.GetEnvironmentVariable("DATABASE_URL_POOLED")
                ?? _configuration["DATABASE_URL_POOLED"]
                ?? Environment.GetEnvironmentVariable("DATABASE_URL")
                ?? _configuration["DATABASE_URL"]
                ?? _configuration.GetConnectionString("DefaultConnection");

            if (string.IsNullOrWhiteSpace(rawConnectionString))
            {
                throw new InvalidOperationException(
                    "Database connection string is not configured. Set DATABASE_URL_POOLED or DATABASE_URL in your environment.");
            }

            var npgsqlConnStr = NormalizeConnectionString(rawConnectionString.Trim());
            _dataSource = NpgsqlDataSource.Create(npgsqlConnStr);
            return _dataSource;
        }
    }

    public static string NormalizeConnectionString(string raw)
    {
        if (!raw.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase) &&
            !raw.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase))
        {
            return raw;
        }

        var uri = new Uri(raw);
        var userInfo = uri.UserInfo.Split(':', 2);
        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.Port > 0 ? uri.Port : 5432,
            Database = uri.AbsolutePath.TrimStart('/'),
            Username = userInfo.Length > 0 ? Uri.UnescapeDataString(userInfo[0]) : string.Empty,
            Password = userInfo.Length > 1 ? Uri.UnescapeDataString(userInfo[1]) : string.Empty,
            SslMode = SslMode.Require
        };

        var query = HttpUtility.ParseQueryString(uri.Query);
        var sslMode = query["sslmode"];
        if (!string.IsNullOrWhiteSpace(sslMode) &&
            Enum.TryParse<SslMode>(sslMode.Replace("-", ""), ignoreCase: true, out var parsedSsl))
        {
            builder.SslMode = parsedSsl;
        }

        var channelBinding = query["channel_binding"];
        if (!string.IsNullOrWhiteSpace(channelBinding) &&
            Enum.TryParse<ChannelBinding>(channelBinding.Replace("-", ""), ignoreCase: true, out var parsedChannelBinding))
        {
            builder.ChannelBinding = parsedChannelBinding;
        }

        return builder.ConnectionString;
    }

    public static string ResolveRuntimeConnectionString(IConfiguration configuration)
    {
        var raw =
            Environment.GetEnvironmentVariable("DATABASE_URL_POOLED")
            ?? configuration["DATABASE_URL_POOLED"]
            ?? Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? configuration["DATABASE_URL"]
            ?? configuration.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                "Database connection string is not configured. Set DATABASE_URL_POOLED or DATABASE_URL in your environment.");
        }

        return NormalizeConnectionString(raw.Trim());
    }

    public static string ResolveMigrationConnectionString(IConfiguration? configuration = null)
    {
        var raw =
            Environment.GetEnvironmentVariable("DATABASE_URL")
            ?? configuration?["DATABASE_URL"]
            ?? Environment.GetEnvironmentVariable("DATABASE_URL_POOLED")
            ?? configuration?["DATABASE_URL_POOLED"]
            ?? configuration?.GetConnectionString("DefaultConnection");

        if (string.IsNullOrWhiteSpace(raw))
        {
            throw new InvalidOperationException(
                "Database connection string is not configured. Set DATABASE_URL (direct/unpooled Neon URL) in your environment.");
        }

        return NormalizeConnectionString(raw.Trim());
    }

    public void Dispose()
    {
        _dataSource?.Dispose();
    }
}
