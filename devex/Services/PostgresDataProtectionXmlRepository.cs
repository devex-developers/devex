using System.Xml.Linq;
using Microsoft.AspNetCore.DataProtection.Repositories;
using Npgsql;

namespace devex.Services;

/// <summary>
/// Persists ASP.NET Core Data Protection keys in PostgreSQL so stateless / multi-instance
/// container deployments (such as Vercel) share the same key ring for antiforgery tokens.
/// </summary>
public sealed class PostgresDataProtectionXmlRepository : IXmlRepository
{
    private const string EnsureTableSql = """
        CREATE TABLE IF NOT EXISTS public.data_protection_keys (
            id SERIAL PRIMARY KEY,
            friendly_name TEXT NOT NULL,
            xml TEXT NOT NULL,
            created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
        );
        """;

    private readonly string _connectionString;
    private readonly ILogger<PostgresDataProtectionXmlRepository> _logger;
    private readonly Lock _initLock = new();
    private volatile bool _tableEnsured;

    public PostgresDataProtectionXmlRepository(
        string connectionString,
        ILogger<PostgresDataProtectionXmlRepository> logger)
    {
        _connectionString = connectionString;
        _logger = logger;
    }

    public IReadOnlyCollection<XElement> GetAllElements()
    {
        EnsureTable();

        var elements = new List<XElement>();
        using var conn = new NpgsqlConnection(_connectionString);
        conn.Open();

        using var cmd = new NpgsqlCommand(
            "SELECT xml FROM public.data_protection_keys ORDER BY id ASC",
            conn);
        using var reader = cmd.ExecuteReader();
        while (reader.Read())
        {
            if (reader.IsDBNull(0)) continue;
            var rawXml = reader.GetString(0);
            if (string.IsNullOrWhiteSpace(rawXml)) continue;

            try
            {
                elements.Add(XElement.Parse(rawXml));
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Skipping malformed Data Protection key XML row.");
            }
        }

        return elements.AsReadOnly();
    }

    public void StoreElement(XElement element, string friendlyName)
    {
        ArgumentNullException.ThrowIfNull(element);
        EnsureTable();

        var serialized = element.ToString(SaveOptions.DisableFormatting);
        var name = string.IsNullOrWhiteSpace(friendlyName) ? Guid.NewGuid().ToString("N") : friendlyName;

        using var conn = new NpgsqlConnection(_connectionString);
        conn.Open();

        using var cmd = new NpgsqlCommand(
            "INSERT INTO public.data_protection_keys (friendly_name, xml) VALUES (@name, @xml)",
            conn);
        cmd.Parameters.AddWithValue("name", name);
        cmd.Parameters.AddWithValue("xml", serialized);
        cmd.ExecuteNonQuery();
    }

    private void EnsureTable()
    {
        if (_tableEnsured) return;

        lock (_initLock)
        {
            if (_tableEnsured) return;

            try
            {
                using var conn = new NpgsqlConnection(_connectionString);
                conn.Open();
                using var cmd = new NpgsqlCommand(EnsureTableSql, conn);
                cmd.ExecuteNonQuery();
            }
            catch (PostgresException ex) when (ex.SqlState is PostgresErrorCodes.DuplicateTable or PostgresErrorCodes.UniqueViolation)
            {
                // Another container instance created public.data_protection_keys concurrently.
            }

            _tableEnsured = true;
        }
    }
}
