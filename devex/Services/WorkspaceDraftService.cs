using System.Text;
using devex.Data;
using devex.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace devex.Services;

public sealed class DraftScenarioNotFoundException(string message) : Exception(message);
public sealed class DraftValidationException(string message) : Exception(message);
public sealed class DraftPayloadTooLargeException(string message) : Exception(message);

/// <summary>
/// Persists and loads per-user, per-scenario workspace code drafts in PostgreSQL.
/// </summary>
public sealed class WorkspaceDraftService
{
    private const int DefaultMaxFileCount = 12;
    private const int DefaultMaxTotalCodeBytes = 131_072; // 128 KB

    private readonly AppDbContext _db;
    private readonly IScenarioService _scenarioService;
    private readonly ITestRunnerService _testRunnerService;
    private readonly CodeExecutionOptions _options;
    private readonly TeamFeedService _teamFeed;

    public WorkspaceDraftService(
        AppDbContext db,
        IScenarioService scenarioService,
        ITestRunnerService testRunnerService,
        IOptions<CodeExecutionOptions> options,
        TeamFeedService teamFeed)
    {
        _db = db;
        _scenarioService = scenarioService;
        _testRunnerService = testRunnerService;
        _options = options.Value;
        _teamFeed = teamFeed;
    }

    public async Task<WorkspaceDraftLoadResponse?> GetDraftAsync(
        Guid userId,
        string scenarioIdOrCode,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            return null;
        }

        var starterFiles = _testRunnerService.LoadStarterFiles(scenario);
        var editableLookup = starterFiles
            .Where(f => !f.IsReadOnly)
            .ToDictionary(f => f.VirtualPath, f => f, StringComparer.OrdinalIgnoreCase);

        var rows = await _db.WorkspaceCodeDrafts
            .AsNoTracking()
            .Where(d => d.UserId == userId && d.ScenarioId == scenario.Id)
            .ToListAsync(ct);

        var files = rows
            .Select(r => editableLookup.TryGetValue(r.FilePath, out var starter)
                ? (Starter: starter, Row: r)
                : default)
            .Where(x => x.Row is not null && x.Starter is not null)
            .OrderBy(x => x.Starter!.SortOrder)
            .ThenBy(x => x.Starter!.VirtualPath, StringComparer.OrdinalIgnoreCase)
            .Select(x => new WorkspaceDraftFileDto(
                x.Starter!.VirtualPath,
                x.Row!.CodeContent,
                x.Row.Language,
                x.Row.UpdatedAt.ToUniversalTime()))
            .ToList();

        DateTimeOffset? latestUpdatedAt = files.Count > 0
            ? files.Max(f => f.UpdatedAt).ToUniversalTime()
            : null;

        var language = files.FirstOrDefault()?.Language ?? "csharp";

        return new WorkspaceDraftLoadResponse(
            scenario.Id,
            scenario.Code,
            files.Count > 0,
            language,
            latestUpdatedAt,
            files);
    }

    public async Task<WorkspaceDraftSaveResponse> SaveDraftAsync(
        Guid userId,
        string scenarioIdOrCode,
        SaveWorkspaceDraftRequest? request,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            throw new DraftScenarioNotFoundException("Scenario not found.");
        }

        if (request?.Files is null || request.Files.Count == 0)
        {
            throw new DraftValidationException("At least one workspace file is required.");
        }

        var maxFileCount = Math.Max(DefaultMaxFileCount, _options.MaxFileCount);
        if (request.Files.Count > maxFileCount)
        {
            throw new DraftValidationException($"Too many workspace files (max {maxFileCount}).");
        }

        var requestLanguage = NormalizeLanguage(request.Language);
        var starterFiles = _testRunnerService.LoadStarterFiles(scenario);
        var starterByPath = starterFiles.ToDictionary(f => f.VirtualPath, f => f, StringComparer.OrdinalIgnoreCase);

        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var editableFiles = new List<(string Path, string Content, string Language)>();
        var maxTotalBytes = Math.Max(DefaultMaxTotalCodeBytes, _options.MaxTotalCodeBytes);
        long totalBytes = 0;

        foreach (var file in request.Files)
        {
            var normalizedPath = NormalizeVirtualPath(file.Path);
            if (!seenPaths.Add(normalizedPath))
            {
                throw new DraftValidationException($"Duplicate file path: '{normalizedPath}'.");
            }

            if (!starterByPath.TryGetValue(normalizedPath, out var starter))
            {
                throw new DraftValidationException(
                    $"Unknown workspace file '{file.Path}' for scenario '{scenario.Code}'.");
            }

            if (starter.IsReadOnly)
            {
                continue;
            }

            var content = file.Content ?? string.Empty;
            var fileBytes = Encoding.UTF8.GetByteCount(content);
            totalBytes += fileBytes;
            if (fileBytes > maxTotalBytes || totalBytes > maxTotalBytes)
            {
                throw new DraftPayloadTooLargeException(
                    $"Code draft exceeds the maximum allowed size of {maxTotalBytes / 1024} KB.");
            }

            var fileLanguage = string.IsNullOrWhiteSpace(file.Language)
                ? requestLanguage
                : NormalizeLanguage(file.Language);

            editableFiles.Add((starter.VirtualPath, content, fileLanguage));
        }

        if (editableFiles.Count == 0)
        {
            throw new DraftValidationException("At least one editable workspace file is required.");
        }

        var now = DateTimeOffset.UtcNow;
        var hadExistingDraft = await _db.WorkspaceCodeDrafts
            .AsNoTracking()
            .AnyAsync(d => d.UserId == userId && d.ScenarioId == scenario.Id, ct);

        await using var tx = await _db.Database.BeginTransactionAsync(ct);
        foreach (var item in editableFiles)
        {
            var newId = Guid.NewGuid();
            await _db.Database.ExecuteSqlAsync($"""
                INSERT INTO public.workspace_code_drafts
                    (id, user_id, scenario_id, file_path, code_content, language, created_at, updated_at)
                VALUES
                    ({newId}, {userId}, {scenario.Id}, {item.Path}, {item.Content}, {item.Language}, {now}, {now})
                ON CONFLICT (user_id, scenario_id, file_path)
                DO UPDATE SET
                    code_content = EXCLUDED.code_content,
                    language = EXCLUDED.language,
                    updated_at = EXCLUDED.updated_at;
                """, ct);
        }

        await tx.CommitAsync(ct);

        TeamUpdateNotificationDto? teamUpdate = null;
        if (!hadExistingDraft)
        {
            teamUpdate = await _teamFeed.TryTriggerDraftSavedAsync(userId, scenario.Id, ct);
        }

        var persistedUpdatedAt = await _db.WorkspaceCodeDrafts
            .AsNoTracking()
            .Where(d => d.UserId == userId && d.ScenarioId == scenario.Id)
            .MaxAsync(d => (DateTimeOffset?)d.UpdatedAt, ct);

        return new WorkspaceDraftSaveResponse(
            Saved: true,
            Status: "saved",
            ScenarioCode: scenario.Code,
            SavedFileCount: editableFiles.Count,
            UpdatedAt: (persistedUpdatedAt ?? now).ToUniversalTime(),
            TeamUpdate: teamUpdate);
    }

    public async Task<WorkspaceDraftResetResponse?> ResetDraftAsync(
        Guid userId,
        string scenarioIdOrCode,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            return null;
        }

        var deletedCount = await _db.WorkspaceCodeDrafts
            .Where(d => d.UserId == userId && d.ScenarioId == scenario.Id)
            .ExecuteDeleteAsync(ct);

        return new WorkspaceDraftResetResponse(
            Reset: true,
            Status: "reset",
            ScenarioCode: scenario.Code,
            DeletedCount: deletedCount,
            UpdatedAt: DateTimeOffset.UtcNow);
    }

    private static string NormalizeLanguage(string? rawLanguage)
    {
        var normalized = string.IsNullOrWhiteSpace(rawLanguage)
            ? "csharp"
            : rawLanguage.Trim().ToLowerInvariant();

        if (normalized.Length > 32 || !string.Equals(normalized, "csharp", StringComparison.Ordinal))
        {
            throw new DraftValidationException($"Unsupported language '{rawLanguage}'.");
        }

        return normalized;
    }

    private static string NormalizeVirtualPath(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            throw new DraftValidationException("File path cannot be empty.");
        }

        var cleaned = rawPath.Replace('\\', '/').Trim().TrimStart('/');
        if (cleaned.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(cleaned))
        {
            throw new DraftValidationException($"Invalid file path: '{rawPath}'.");
        }

        var segments = cleaned.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 ||
            segments.Any(s => s is "." or ".." || s.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0))
        {
            throw new DraftValidationException($"Invalid file path: '{rawPath}'.");
        }

        return string.Join('/', segments);
    }
}
