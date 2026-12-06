using devex.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Design;

namespace devex.Data;

/// <summary>
/// Used by `dotnet ef` CLI commands (migrations add, database update, script).
/// Loads `.env` / `.env.local` and prefers the direct (unpooled) DATABASE_URL.
/// </summary>
public sealed class AppDbContextFactory : IDesignTimeDbContextFactory<AppDbContext>
{
    public AppDbContext CreateDbContext(string[] args)
    {
        DotEnvLoader.LoadIfPresent(Directory.GetCurrentDirectory());

        var connectionString = NeonDatabase.ResolveMigrationConnectionString();
        var optionsBuilder = new DbContextOptionsBuilder<AppDbContext>();
        optionsBuilder.UseNpgsql(connectionString, AppDbContext.ConfigureNpgsql);

        return new AppDbContext(optionsBuilder.Options);
    }
}
