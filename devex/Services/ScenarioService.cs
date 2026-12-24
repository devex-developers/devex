using System.Text.Json;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;

namespace devex.Services;

/// <summary>
/// Provides read/search/filter operations over published simulation scenarios.
/// </summary>
public sealed class ScenarioService : IScenarioService
{
    private readonly AppDbContext _db;
    private readonly ScenarioCatalogCache? _catalogCache;

    public ScenarioService(AppDbContext db, ScenarioCatalogCache? catalogCache = null)
    {
        _db = db;
        _catalogCache = catalogCache;
    }

    public static bool TryParseDifficultyFilter(string? value, out DifficultyLevel? parsed)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            parsed = null;
            return true;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "beginner":
                parsed = DifficultyLevel.Beginner;
                return true;
            case "intermediate":
                parsed = DifficultyLevel.Intermediate;
                return true;
            case "advanced":
                parsed = DifficultyLevel.Advanced;
                return true;
            default:
                parsed = null;
                return false;
        }
    }

    public static IReadOnlyList<string> NormalizeSkillFilters(IEnumerable<string>? rawSkills)
    {
        if (rawSkills is null)
        {
            return [];
        }

        return rawSkills
            .SelectMany(s => (s ?? string.Empty).Split(',', StringSplitOptions.RemoveEmptyEntries))
            .Select(s => s.Trim())
            .Where(s => !string.IsNullOrEmpty(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public async Task<IReadOnlyList<PublishedScenarioCatalogEntry>> GetPublishedCatalogEntriesAsync(
        CancellationToken ct = default)
    {
        if (_catalogCache is not null &&
            _catalogCache.TryGetPublished(out var cached) &&
            cached is not null)
        {
            return cached;
        }

        // Slim projection: intentionally excludes StarterFiles (large C# source JSON) from catalog queries.
        var rows = await _db.Scenarios
            .AsNoTracking()
            .Where(s => s.IsPublished)
            .OrderBy(s => s.Code)
            .Select(s => new
            {
                s.Id,
                s.Code,
                s.Title,
                s.RoleTrack,
                s.DifficultyLevel,
                s.SourceType,
                s.XpReward,
                s.EstimatedMinutes,
                s.RequiredSkills,
                s.CompanyContext,
                s.TeamContext,
                s.ProjectBrief
            })
            .ToListAsync(ct);

        var entries = rows
            .Select(s => new PublishedScenarioCatalogEntry(
                s.Id,
                s.Code,
                s.Title,
                s.RoleTrack,
                s.DifficultyLevel.ToDbString(),
                s.SourceType.ToDbString(),
                s.XpReward,
                s.EstimatedMinutes,
                s.RequiredSkills,
                ParseCompanyContext(s.CompanyContext),
                ParseTeamContext(s.TeamContext),
                ParseOverview(s.ProjectBrief)))
            .ToList();

        _catalogCache?.SetPublished(entries);
        return entries;
    }

    public async Task<ScenarioCatalogResponse> ListPublishedScenariosAsync(
        string? query,
        DifficultyLevel? difficulty,
        IReadOnlyCollection<string>? skills,
        string? roleTrack,
        Guid? userId = null,
        EnrollmentStatus? enrollmentStatus = null,
        CancellationToken ct = default)
    {
        var allPublished = await GetPublishedCatalogEntriesAsync(ct);

        var enrollmentsByScenario = new Dictionary<Guid, ScenarioEnrollmentSummaryDto>();
        if (userId.HasValue)
        {
            var userEnrollments = await _db.SimulationEnrollments
                .AsNoTracking()
                .Where(e => e.UserId == userId.Value)
                .ToListAsync(ct);

            foreach (var enrollment in userEnrollments)
            {
                if (enrollment.Status != EnrollmentStatus.Dropped || enrollmentStatus == EnrollmentStatus.Dropped)
                {
                    enrollmentsByScenario[enrollment.ScenarioId] = EnrollmentService.MapSummary(enrollment);
                }
            }
        }

        var publishedIds = allPublished.Select(s => s.Id).ToHashSet();
        var activeCount = enrollmentsByScenario.Count(kv => publishedIds.Contains(kv.Key) && kv.Value.Status == "active");
        var pausedCount = enrollmentsByScenario.Count(kv => publishedIds.Contains(kv.Key) && kv.Value.Status == "paused");
        var completedCount = enrollmentsByScenario.Count(kv => publishedIds.Contains(kv.Key) && kv.Value.Status == "completed");
        var earnedXp = allPublished
            .Where(s => enrollmentsByScenario.TryGetValue(s.Id, out var e) && e.Status == "completed")
            .Sum(s => s.XpReward);

        var availableSkills = allPublished
            .SelectMany(s => s.RequiredSkills)
            .Where(s => !string.IsNullOrWhiteSpace(s))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(s => s, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var availableRoleTracks = allPublished
            .Select(s => s.RoleTrack)
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(r => r, StringComparer.OrdinalIgnoreCase)
            .ToList();

        IEnumerable<ScenarioSummaryDto> mapped = allPublished.Select(s => new ScenarioSummaryDto(
            s.Id,
            s.Code,
            s.Title,
            s.RoleTrack,
            s.DifficultyLevel,
            s.SourceType,
            s.XpReward,
            s.EstimatedMinutes,
            s.RequiredSkills,
            s.CompanyContext,
            s.TeamContext,
            s.Overview,
            enrollmentsByScenario.GetValueOrDefault(s.Id)));

        if (difficulty.HasValue)
        {
            var expectedDifficulty = difficulty.Value.ToDbString();
            mapped = mapped.Where(s => string.Equals(s.DifficultyLevel, expectedDifficulty, StringComparison.OrdinalIgnoreCase));
        }

        if (skills is { Count: > 0 })
        {
            mapped = mapped.Where(s => skills.Any(selected =>
                s.RequiredSkills.Any(req => string.Equals(req, selected, StringComparison.OrdinalIgnoreCase))));
        }

        if (!string.IsNullOrWhiteSpace(roleTrack))
        {
            var trimmedTrack = roleTrack.Trim();
            mapped = mapped.Where(s => string.Equals(s.RoleTrack, trimmedTrack, StringComparison.OrdinalIgnoreCase));
        }

        if (enrollmentStatus.HasValue)
        {
            var expectedStatus = enrollmentStatus.Value.ToDbString();
            mapped = mapped.Where(s => s.Enrollment is not null
                && string.Equals(s.Enrollment.Status, expectedStatus, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            mapped = mapped.Where(s => MatchesSearch(s, term));
        }

        var scenarios = mapped
            .OrderBy(s => s.Enrollment?.Status switch
            {
                "active" => 0,
                "paused" => 1,
                "completed" => 3,
                _ => 2
            })
            .ThenBy(s => s.Code, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new ScenarioCatalogResponse(
            scenarios,
            allPublished.Count,
            availableSkills,
            availableRoleTracks,
            activeCount,
            pausedCount,
            completedCount,
            earnedXp);
    }

    public async Task<ScenarioDetailDto?> GetScenarioForPreviewAsync(
        string idOrCode,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idOrCode))
        {
            return null;
        }

        var trimmed = idOrCode.Trim();
        ScenarioEntity? entity;

        if (Guid.TryParse(trimmed, out var id))
        {
            entity = await _db.Scenarios
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == id, ct);
        }
        else
        {
            var normalizedCode = trimmed.ToUpperInvariant();
            entity = await _db.Scenarios
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Code.ToUpper() == normalizedCode, ct);
        }

        return entity is null ? null : MapDetail(entity, enrollment: null);
    }

    public async Task<ScenarioDetailDto?> GetPublishedScenarioAsync(
        string idOrCode,
        Guid? userId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(idOrCode))
        {
            return null;
        }

        var trimmed = idOrCode.Trim();
        ScenarioEntity? entity;

        if (Guid.TryParse(trimmed, out var id))
        {
            entity = await _db.Scenarios
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.IsPublished && s.Id == id, ct);
        }
        else
        {
            var normalizedCode = trimmed.ToUpperInvariant();
            entity = await _db.Scenarios
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.IsPublished && s.Code.ToUpper() == normalizedCode, ct);
        }

        if (entity is null)
        {
            return null;
        }

        ScenarioEnrollmentSummaryDto? enrollmentSummary = null;
        if (userId.HasValue)
        {
            var enrollment = await _db.SimulationEnrollments
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId.Value && e.ScenarioId == entity.Id, ct);

            if (enrollment is not null && enrollment.Status != EnrollmentStatus.Dropped)
            {
                enrollmentSummary = EnrollmentService.MapSummary(enrollment);
            }
        }

        return MapDetail(entity, enrollmentSummary);
    }

    private static bool MatchesSearch(ScenarioSummaryDto s, string term)
    {
        return ContainsIgnoreCase(s.Code, term)
            || ContainsIgnoreCase(s.Title, term)
            || ContainsIgnoreCase(s.RoleTrack, term)
            || ContainsIgnoreCase(s.Overview, term)
            || ContainsIgnoreCase(s.CompanyContext.Name, term)
            || ContainsIgnoreCase(s.CompanyContext.Location, term)
            || ContainsIgnoreCase(s.CompanyContext.Industry, term)
            || ContainsIgnoreCase(s.CompanyContext.Summary, term)
            || ContainsIgnoreCase(s.TeamContext.SquadName, term)
            || ContainsIgnoreCase(s.TeamContext.LeadRole, term)
            || ContainsIgnoreCase(s.TeamContext.TicketId, term)
            || ContainsIgnoreCase(s.TeamContext.SprintGoal, term)
            || s.RequiredSkills.Any(skill => ContainsIgnoreCase(skill, term));
    }

    private static bool ContainsIgnoreCase(string? source, string term) =>
        !string.IsNullOrEmpty(source) && source.Contains(term, StringComparison.OrdinalIgnoreCase);

    private static ScenarioDetailDto MapDetail(ScenarioEntity entity, ScenarioEnrollmentSummaryDto? enrollment)
    {
        return new ScenarioDetailDto(
            entity.Id,
            entity.Code,
            entity.Title,
            entity.RoleTrack,
            entity.DifficultyLevel.ToDbString(),
            entity.SourceType.ToDbString(),
            entity.XpReward,
            entity.EstimatedMinutes,
            entity.RequiredSkills,
            ParseCompanyContext(entity.CompanyContext),
            ParseTeamContext(entity.TeamContext),
            ParseJsonElement(entity.ProjectBrief, "{}"),
            ParseJsonElement(entity.StarterFiles, "[]"),
            enrollment);
    }

    private static ScenarioCompanyContextDto ParseCompanyContext(string json)
    {
        using var doc = ParseJsonDocument(json, "{}");
        var root = doc.RootElement;
        return new ScenarioCompanyContextDto(
            GetString(root, "name"),
            GetString(root, "location"),
            GetString(root, "industry"),
            GetString(root, "summary"));
    }

    private static ScenarioTeamContextDto ParseTeamContext(string json)
    {
        using var doc = ParseJsonDocument(json, "{}");
        var root = doc.RootElement;
        return new ScenarioTeamContextDto(
            GetString(root, "squadName"),
            GetString(root, "leadRole"),
            GetString(root, "ticketId"),
            GetString(root, "sprintGoal"));
    }

    private static string ParseOverview(string projectBriefJson)
    {
        using var doc = ParseJsonDocument(projectBriefJson, "{}");
        return GetString(doc.RootElement, "overview");
    }

    private static string GetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString() ?? string.Empty;
        }

        return string.Empty;
    }

    private static JsonDocument ParseJsonDocument(string json, string fallback)
    {
        try
        {
            return JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? fallback : json);
        }
        catch (JsonException)
        {
            return JsonDocument.Parse(fallback);
        }
    }

    private static JsonElement ParseJsonElement(string json, string fallback)
    {
        using var doc = ParseJsonDocument(json, fallback);
        return doc.RootElement.Clone();
    }
}
