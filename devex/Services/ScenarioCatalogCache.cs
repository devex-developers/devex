using devex.Models;
using Microsoft.Extensions.Caching.Memory;

namespace devex.Services;

/// <summary>
/// Pre-parsed, lightweight catalog snapshot of a published scenario (without heavy starter code JSON).
/// </summary>
public sealed record PublishedScenarioCatalogEntry(
    Guid Id,
    string Code,
    string Title,
    string RoleTrack,
    string DifficultyLevel,
    string SourceType,
    int XpReward,
    int EstimatedMinutes,
    IReadOnlyList<string> RequiredSkills,
    ScenarioCompanyContextDto CompanyContext,
    ScenarioTeamContextDto TeamContext,
    string Overview);

/// <summary>
/// Short-lived in-memory cache for published scenario catalog metadata.
/// Invalidated immediately whenever Content Studio creates, edits, publishes, archives, or deletes a scenario.
/// </summary>
public sealed class ScenarioCatalogCache
{
    private const string CacheKey = "scenarios:published:catalog:v1";
    private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);
    private readonly IMemoryCache _cache;

    public ScenarioCatalogCache(IMemoryCache cache)
    {
        _cache = cache;
    }

    public bool TryGetPublished(out IReadOnlyList<PublishedScenarioCatalogEntry>? entries)
    {
        if (_cache.TryGetValue(CacheKey, out IReadOnlyList<PublishedScenarioCatalogEntry>? cached) && cached is not null)
        {
            entries = cached;
            return true;
        }

        entries = null;
        return false;
    }

    public void SetPublished(IReadOnlyList<PublishedScenarioCatalogEntry> entries)
    {
        _cache.Set(CacheKey, entries, Ttl);
    }

    public void Invalidate()
    {
        _cache.Remove(CacheKey);
    }
}
