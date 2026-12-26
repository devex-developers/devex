using devex.Services;
using Microsoft.Extensions.Configuration;
using Npgsql;

namespace devex.Tests;

[TestFixture]
public sealed class ConfigurationHelpersTests
{
    private string? _origDatabaseUrl;
    private string? _origDatabaseUrlPooled;

    [SetUp]
    public void SetUp()
    {
        _origDatabaseUrl = Environment.GetEnvironmentVariable("DATABASE_URL");
        _origDatabaseUrlPooled = Environment.GetEnvironmentVariable("DATABASE_URL_POOLED");
        Environment.SetEnvironmentVariable("DATABASE_URL", null);
        Environment.SetEnvironmentVariable("DATABASE_URL_POOLED", null);
    }

    [TearDown]
    public void TearDown()
    {
        Environment.SetEnvironmentVariable("DATABASE_URL", _origDatabaseUrl);
        Environment.SetEnvironmentVariable("DATABASE_URL_POOLED", _origDatabaseUrlPooled);
    }

    [Test]
    public void NormalizeConnectionString_WithKeyValueString_ReturnsUnchanged()
    {
        const string kv = "Host=localhost;Port=5432;Database=devex;Username=dev;Password=secret";

        var normalized = NeonDatabase.NormalizeConnectionString(kv);

        Assert.That(normalized, Is.EqualTo(kv));
    }

    [Test]
    public void NormalizeConnectionString_WithPostgresUri_ParsesCredentialsPortAndQueryOptions()
    {
        const string uri = "postgresql://app%5Fuser:p%40ss%3Aword@ep-cool-db.neon.tech:5433/devex_db?sslmode=verify-full&channel_binding=require";

        var normalized = NeonDatabase.NormalizeConnectionString(uri);
        var builder = new NpgsqlConnectionStringBuilder(normalized);

        Assert.Multiple(() =>
        {
            Assert.That(builder.Host, Is.EqualTo("ep-cool-db.neon.tech"));
            Assert.That(builder.Port, Is.EqualTo(5433));
            Assert.That(builder.Database, Is.EqualTo("devex_db"));
            Assert.That(builder.Username, Is.EqualTo("app_user"));
            Assert.That(builder.Password, Is.EqualTo("p@ss:word"));
            Assert.That(builder.SslMode, Is.EqualTo(SslMode.VerifyFull));
            Assert.That(builder.ChannelBinding, Is.EqualTo(ChannelBinding.Require));
        });
    }

    [Test]
    public void NormalizeConnectionString_WithPostgresSchemeAndNoPort_DefaultsToPort5432AndSslRequire()
    {
        const string uri = "postgres://reader:secret@db.example.com/analytics";

        var builder = new NpgsqlConnectionStringBuilder(NeonDatabase.NormalizeConnectionString(uri));

        Assert.Multiple(() =>
        {
            Assert.That(builder.Port, Is.EqualTo(5432));
            Assert.That(builder.SslMode, Is.EqualTo(SslMode.Require));
            Assert.That(builder.Database, Is.EqualTo("analytics"));
        });
    }

    [Test]
    public void ResolveConnectionStrings_PrefersPooledForRuntimeAndDirectForMigrations()
    {
        var config = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["DATABASE_URL_POOLED"] = "Host=pooled.neon.tech;Database=devex",
                ["DATABASE_URL"] = "Host=direct.neon.tech;Database=devex"
            })
            .Build();

        var runtime = NeonDatabase.ResolveRuntimeConnectionString(config);
        var migration = NeonDatabase.ResolveMigrationConnectionString(config);

        Assert.Multiple(() =>
        {
            Assert.That(runtime, Does.Contain("pooled.neon.tech"));
            Assert.That(migration, Does.Contain("direct.neon.tech"));
        });
    }

    [Test]
    public void ResolveConnectionStrings_WhenUnconfigured_ThrowsInvalidOperationException()
    {
        var emptyConfig = new ConfigurationBuilder().Build();

        Assert.Multiple(() =>
        {
            Assert.That(() => NeonDatabase.ResolveRuntimeConnectionString(emptyConfig), Throws.InvalidOperationException);
            Assert.That(() => NeonDatabase.ResolveMigrationConnectionString(emptyConfig), Throws.InvalidOperationException);
        });
    }

    [Test]
    public void DotEnvLoader_LoadIfPresent_LoadsQuotedValuesAndNeverOverwritesExistingEnvVars()
    {
        var suffix = Guid.NewGuid().ToString("N")[..8];
        var plainKey = $"DEVEX_TEST_PLAIN_{suffix}";
        var doubleQuotedKey = $"DEVEX_TEST_DQ_{suffix}";
        var singleQuotedKey = $"DEVEX_TEST_SQ_{suffix}";
        var existingKey = $"DEVEX_TEST_EXISTING_{suffix}";

        var tempRoot = Path.Combine(Path.GetTempPath(), $"devex-dotenv-{suffix}");
        var contentRoot = Path.Combine(tempRoot, "app");
        Directory.CreateDirectory(contentRoot);

        try
        {
            Environment.SetEnvironmentVariable(existingKey, "host-value");

            File.WriteAllText(
                Path.Combine(contentRoot, ".env"),
                $"""
                # Comment line should be ignored
                MALFORMED_LINE_WITHOUT_EQUALS
                {plainKey}=plain-value
                {doubleQuotedKey}="double quoted"
                {singleQuotedKey}='single quoted'
                {existingKey}=file-should-not-override
                """);

            DotEnvLoader.LoadIfPresent(contentRoot);

            Assert.Multiple(() =>
            {
                Assert.That(Environment.GetEnvironmentVariable(plainKey), Is.EqualTo("plain-value"));
                Assert.That(Environment.GetEnvironmentVariable(doubleQuotedKey), Is.EqualTo("double quoted"));
                Assert.That(Environment.GetEnvironmentVariable(singleQuotedKey), Is.EqualTo("single quoted"));
                Assert.That(Environment.GetEnvironmentVariable(existingKey), Is.EqualTo("host-value"));
            });
        }
        finally
        {
            Environment.SetEnvironmentVariable(plainKey, null);
            Environment.SetEnvironmentVariable(doubleQuotedKey, null);
            Environment.SetEnvironmentVariable(singleQuotedKey, null);
            Environment.SetEnvironmentVariable(existingKey, null);
            if (Directory.Exists(tempRoot))
            {
                Directory.Delete(tempRoot, recursive: true);
            }
        }
    }
}
