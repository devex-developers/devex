using System.Text.Json;
using System.Text.RegularExpressions;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace devex.Services;

public sealed class ContentManagementException(
    string message,
    int statusCode = StatusCodes.Status400BadRequest,
    object? details = null) : Exception(message)
{
    public int StatusCode { get; } = statusCode;
    public object? Details { get; } = details;
}

/// <summary>
/// Full CRUD, publishing, archiving, template hydration, and isolated runner validation
/// for DevEx simulation scenarios (Spec: FR-36, FR-38, R-01, R-02).
/// </summary>
public sealed partial class ContentManagementService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly AppDbContext _db;
    private readonly ITestRunnerService _testRunner;
    private readonly IRunnerSpecValidator _runnerValidator;
    private readonly ILogger<ContentManagementService> _logger;
    private readonly ScenarioCatalogCache? _catalogCache;

    public ContentManagementService(
        AppDbContext db,
        ITestRunnerService testRunner,
        IRunnerSpecValidator runnerValidator,
        ILogger<ContentManagementService> logger,
        ScenarioCatalogCache? catalogCache = null)
    {
        _db = db;
        _testRunner = testRunner;
        _runnerValidator = runnerValidator;
        _logger = logger;
        _catalogCache = catalogCache;
    }

    public async Task<ContentScenariosListResponse> ListScenariosAsync(
        string? query,
        string? difficulty,
        string? status,
        CancellationToken ct = default)
    {
        var entities = await _db.Scenarios
            .AsNoTracking()
            .OrderByDescending(s => s.UpdatedAt)
            .ThenBy(s => s.Code)
            .ToListAsync(ct);

        var enrollmentCounts = await _db.SimulationEnrollments
            .AsNoTracking()
            .GroupBy(e => e.ScenarioId)
            .Select(g => new { ScenarioId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.ScenarioId, x => x.Count, ct);

        var summaries = entities.Select(e => MapSummary(e, enrollmentCounts.GetValueOrDefault(e.Id))).ToList();

        var stats = new ContentCatalogStatsDto(
            TotalScenarios: summaries.Count,
            PublishedCount: summaries.Count(s => s.ContentStatus == "published"),
            DraftCount: summaries.Count(s => s.ContentStatus == "draft"),
            ArchivedCount: summaries.Count(s => s.ContentStatus == "archived"));

        IEnumerable<ContentScenarioSummaryDto> filtered = summaries;

        if (!string.IsNullOrWhiteSpace(difficulty))
        {
            var d = difficulty.Trim().ToLowerInvariant();
            if (d is "beginner" or "intermediate" or "advanced")
            {
                filtered = filtered.Where(s => s.DifficultyLevel == d);
            }
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            var st = status.Trim().ToLowerInvariant();
            if (st is "published" or "draft" or "archived")
            {
                filtered = filtered.Where(s => s.ContentStatus == st);
            }
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            filtered = filtered.Where(s =>
                s.Code.Contains(term, StringComparison.OrdinalIgnoreCase)
                || s.Title.Contains(term, StringComparison.OrdinalIgnoreCase)
                || s.RoleTrack.Contains(term, StringComparison.OrdinalIgnoreCase)
                || s.RequiredSkills.Any(sk => sk.Contains(term, StringComparison.OrdinalIgnoreCase)));
        }

        return new ContentScenariosListResponse(filtered.ToList(), stats);
    }

    public async Task<ContentScenarioDetailDto?> GetScenarioAsync(Guid id, CancellationToken ct = default)
    {
        var entity = await _db.Scenarios
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == id, ct);

        if (entity is null) return null;

        var enrollments = await _db.SimulationEnrollments
            .AsNoTracking()
            .CountAsync(e => e.ScenarioId == id, ct);

        return MapDetail(entity, enrollments);
    }

    public async Task<ContentScenarioDetailDto> CreateScenarioAsync(
        Guid actorUserId,
        SaveScenarioRequest request,
        string? clientIp,
        CancellationToken ct = default)
    {
        var normalized = ValidateAndNormalizeRequest(request, enforcePublishReadiness: request.PublishNow);

        var codeExists = await _db.Scenarios
            .AsNoTracking()
            .AnyAsync(s => s.Code.ToUpper() == normalized.Code, ct);

        if (codeExists)
        {
            throw new ContentManagementException(
                $"A scenario with code '{normalized.Code}' already exists.",
                StatusCodes.Status409Conflict);
        }

        var now = DateTimeOffset.UtcNow;
        var contentStatus = request.PublishNow ? "published" : "draft";

        var entity = new ScenarioEntity
        {
            Id = Guid.NewGuid(),
            Code = normalized.Code,
            Title = normalized.Title,
            RoleTrack = normalized.RoleTrack,
            DifficultyLevel = normalized.Difficulty,
            SourceType = normalized.SourceType,
            XpReward = normalized.XpReward,
            EstimatedMinutes = normalized.EstimatedMinutes,
            RequiredSkills = normalized.RequiredSkills,
            CompanyContext = JsonSerializer.Serialize(normalized.CompanyContext, JsonOptions),
            TeamContext = SerializeTeamContext(normalized.TeamContext, normalized.TeamScripts),
            ProjectBrief = SerializeProjectBrief(normalized, contentStatus, archivedAt: null),
            StarterFiles = JsonSerializer.Serialize(normalized.StarterFiles, JsonOptions),
            IsPublished = request.PublishNow,
            CreatedBy = actorUserId,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.Scenarios.Add(entity);
        try
        {
            await _db.SaveChangesAsync(ct);
            _catalogCache?.Invalidate();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ContentManagementException(
                $"A scenario with code '{normalized.Code}' already exists.",
                StatusCodes.Status409Conflict);
        }

        _logger.LogInformation(
            "CONTENT_AUDIT action=SCENARIO_CREATE actorUserId={ActorUserId} scenarioId={ScenarioId} code={Code} status={Status} clientIp={ClientIp}",
            actorUserId, entity.Id, entity.Code, contentStatus, clientIp ?? "unknown");

        return MapDetail(entity, 0);
    }

    public async Task<ContentScenarioDetailDto> UpdateScenarioAsync(
        Guid actorUserId,
        Guid scenarioId,
        SaveScenarioRequest request,
        string? clientIp,
        CancellationToken ct = default)
    {
        var entity = await _db.Scenarios.FirstOrDefaultAsync(s => s.Id == scenarioId, ct);
        if (entity is null)
        {
            throw new ContentManagementException("Scenario not found.", StatusCodes.Status404NotFound);
        }

        var currentStatus = ResolveContentStatus(entity);
        var nextStatus = request.PublishNow ? "published" : currentStatus;
        var enforcePublish = nextStatus == "published";

        var normalized = ValidateAndNormalizeRequest(request, enforcePublishReadiness: enforcePublish);

        if (!string.Equals(entity.Code, normalized.Code, StringComparison.OrdinalIgnoreCase))
        {
            var duplicate = await _db.Scenarios
                .AsNoTracking()
                .AnyAsync(s => s.Id != scenarioId && s.Code.ToUpper() == normalized.Code, ct);

            if (duplicate)
            {
                throw new ContentManagementException(
                    $"Another scenario already uses code '{normalized.Code}'.",
                    StatusCodes.Status409Conflict);
            }
        }

        var existingArchivedAt = nextStatus == "archived" ? ResolveArchivedAt(entity) : null;

        entity.Code = normalized.Code;
        entity.Title = normalized.Title;
        entity.RoleTrack = normalized.RoleTrack;
        entity.DifficultyLevel = normalized.Difficulty;
        entity.SourceType = normalized.SourceType;
        entity.XpReward = normalized.XpReward;
        entity.EstimatedMinutes = normalized.EstimatedMinutes;
        entity.RequiredSkills = normalized.RequiredSkills;
        entity.CompanyContext = JsonSerializer.Serialize(normalized.CompanyContext, JsonOptions);
        entity.TeamContext = SerializeTeamContext(normalized.TeamContext, normalized.TeamScripts);
        entity.ProjectBrief = SerializeProjectBrief(normalized, nextStatus, existingArchivedAt);
        entity.StarterFiles = JsonSerializer.Serialize(normalized.StarterFiles, JsonOptions);
        entity.IsPublished = nextStatus == "published";
        entity.UpdatedAt = DateTimeOffset.UtcNow;

        try
        {
            await _db.SaveChangesAsync(ct);
            _catalogCache?.Invalidate();
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            throw new ContentManagementException(
                $"Another scenario already uses code '{normalized.Code}'.",
                StatusCodes.Status409Conflict);
        }

        var enrollments = await _db.SimulationEnrollments
            .AsNoTracking()
            .CountAsync(e => e.ScenarioId == scenarioId, ct);

        _logger.LogInformation(
            "CONTENT_AUDIT action=SCENARIO_UPDATE actorUserId={ActorUserId} scenarioId={ScenarioId} code={Code} status={Status} clientIp={ClientIp}",
            actorUserId, entity.Id, entity.Code, nextStatus, clientIp ?? "unknown");

        return MapDetail(entity, enrollments);
    }

    public async Task<ContentScenarioDetailDto> SetScenarioLifecycleAsync(
        Guid actorUserId,
        Guid scenarioId,
        string targetStatus,
        string? clientIp,
        CancellationToken ct = default)
    {
        var entity = await _db.Scenarios.FirstOrDefaultAsync(s => s.Id == scenarioId, ct);
        if (entity is null)
        {
            throw new ContentManagementException("Scenario not found.", StatusCodes.Status404NotFound);
        }

        var detail = MapDetail(entity, 0);

        if (targetStatus == "published")
        {
            var (aligned, issues, _) = _runnerValidator.ValidateAlignment(
                detail.StarterFiles,
                detail.TestSuiteSource,
                detail.SampleRunnerSource,
                detail.RunnerSpec);

            if (!aligned)
            {
                var firstErr = issues.FirstOrDefault(i => i.Severity == "error")?.Message
                    ?? "Scenario failed isolated runner alignment validation.";
                throw new ContentManagementException(
                    $"Cannot publish until runner alignment issues are fixed: {firstErr}",
                    StatusCodes.Status400BadRequest,
                    new { issues });
            }

            if (string.IsNullOrWhiteSpace(detail.Overview) || detail.FunctionalRequirements.Count == 0)
            {
                throw new ContentManagementException(
                    "Cannot publish: project brief requires an overview and at least one functional requirement.");
            }
        }

        var now = DateTimeOffset.UtcNow;
        DateTimeOffset? archivedAt = targetStatus == "archived" ? now : null;

        entity.ProjectBrief = PatchBriefLifecycle(entity.ProjectBrief, targetStatus, archivedAt);
        entity.IsPublished = targetStatus == "published";
        entity.UpdatedAt = now;

        await _db.SaveChangesAsync(ct);
        _catalogCache?.Invalidate();

        var enrollments = await _db.SimulationEnrollments
            .AsNoTracking()
            .CountAsync(e => e.ScenarioId == scenarioId, ct);

        _logger.LogInformation(
            "CONTENT_AUDIT action=SCENARIO_LIFECYCLE actorUserId={ActorUserId} scenarioId={ScenarioId} code={Code} targetStatus={TargetStatus} clientIp={ClientIp}",
            actorUserId, entity.Id, entity.Code, targetStatus, clientIp ?? "unknown");

        return MapDetail(entity, enrollments);
    }

    public async Task DeleteDraftScenarioAsync(
        Guid actorUserId,
        Guid scenarioId,
        string? clientIp,
        CancellationToken ct = default)
    {
        var entity = await _db.Scenarios.FirstOrDefaultAsync(s => s.Id == scenarioId, ct);
        if (entity is null)
        {
            throw new ContentManagementException("Scenario not found.", StatusCodes.Status404NotFound);
        }

        if (entity.IsPublished)
        {
            throw new ContentManagementException(
                "Archive a published scenario before permanently deleting it.",
                StatusCodes.Status409Conflict);
        }

        var enrollments = await _db.SimulationEnrollments
            .AsNoTracking()
            .CountAsync(e => e.ScenarioId == scenarioId, ct);

        if (enrollments > 0)
        {
            throw new ContentManagementException(
                "Scenarios with existing learner enrollments cannot be permanently deleted. Archive it instead to preserve learner history.",
                StatusCodes.Status409Conflict);
        }

        var code = entity.Code;
        _db.Scenarios.Remove(entity);
        await _db.SaveChangesAsync(ct);
        _catalogCache?.Invalidate();

        _logger.LogInformation(
            "CONTENT_AUDIT action=SCENARIO_DELETE actorUserId={ActorUserId} scenarioId={ScenarioId} code={Code} clientIp={ClientIp}",
            actorUserId, scenarioId, code, clientIp ?? "unknown");
    }

    public async Task<RunnerValidationResultDto> ValidateInRunnerAsync(
        ValidateRunnerRequest request,
        CancellationToken ct = default)
    {
        var (aligned, issues, parsedTests) = _runnerValidator.ValidateAlignment(
            request.StarterFiles,
            request.TestSuiteSource,
            request.SampleRunnerSource,
            request.RunnerSpec);

        if (!aligned)
        {
            return new RunnerValidationResultDto(false, issues, parsedTests, null, null);
        }

        var starterInputs = (request.StarterFiles ?? [])
            .Where(f => !string.IsNullOrWhiteSpace(f.VirtualPath))
            .Select(f => new CodeFileInput((f.VirtualPath ?? string.Empty).Replace('\\', '/').Trim().TrimStart('/'), f.Content ?? string.Empty))
            .ToList();

        var (testRun, sampleRun) = await _testRunner.ValidateDraftInRunnerAsync(
            request.ScenarioCode ?? "DRAFT",
            starterInputs,
            request.TestSuiteSource,
            request.SampleRunnerSource,
            request.RunSampleHarness,
            ct);

        return new RunnerValidationResultDto(aligned, issues, parsedTests, testRun, sampleRun);
    }

    private sealed record NormalizedScenarioData(
        string Code,
        string Title,
        string RoleTrack,
        DifficultyLevel Difficulty,
        ScenarioSource SourceType,
        int XpReward,
        int EstimatedMinutes,
        List<string> RequiredSkills,
        ScenarioCompanyContextDto CompanyContext,
        ScenarioTeamContextDto TeamContext,
        ScenarioTeamScriptsDto? TeamScripts,
        string Overview,
        List<ScenarioRequirementDto> FunctionalRequirements,
        List<string> Constraints,
        List<ScenarioTaskDto> Tasks,
        List<ScenarioStarterFileAuthoringDto> StarterFiles,
        string TestSuiteSource,
        string SampleRunnerSource,
        ScenarioEvaluationCriteriaDto EvaluationCriteria,
        ScenarioRunnerSpecDto RunnerSpec,
        string? TemplateId);

    private NormalizedScenarioData ValidateAndNormalizeRequest(SaveScenarioRequest req, bool enforcePublishReadiness)
    {
        var code = (req.Code ?? string.Empty).Trim().ToUpperInvariant();
        if (!ScenarioCodeRegex().IsMatch(code))
        {
            throw new ContentManagementException(
                "Scenario code must be 3-32 characters using uppercase letters, digits, and hyphens (e.g., SCEN-CS-005).");
        }

        var title = (req.Title ?? string.Empty).Trim();
        if (title.Length < 4 || title.Length > 140)
        {
            throw new ContentManagementException("Title must be between 4 and 140 characters.");
        }

        var roleTrack = (req.RoleTrack ?? string.Empty).Trim();
        if (roleTrack.Length < 2 || roleTrack.Length > 80)
        {
            throw new ContentManagementException("Role track must be between 2 and 80 characters.");
        }

        if (!ScenarioService.TryParseDifficultyFilter(req.DifficultyLevel, out var parsedDiff) || !parsedDiff.HasValue)
        {
            throw new ContentManagementException("Difficulty must be beginner, intermediate, or advanced.");
        }

        var sourceType = PostgresEnumMappings.ParseScenarioSource(req.SourceType);

        if (req.XpReward < 10 || req.XpReward > 5000)
        {
            throw new ContentManagementException("XP reward must be between 10 and 5000.");
        }

        if (req.EstimatedMinutes < 5 || req.EstimatedMinutes > 480)
        {
            throw new ContentManagementException("Estimated duration must be between 5 and 480 minutes.");
        }

        var skills = (req.RequiredSkills ?? [])
            .Select(s => (s ?? string.Empty).Trim())
            .Where(s => s.Length > 0 && s.Length <= 40)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Take(12)
            .ToList();

        if (skills.Count == 0)
        {
            skills.Add("C#");
        }

        var company = req.CompanyContext;
        var cleanCompany = new ScenarioCompanyContextDto(
            Name: string.IsNullOrWhiteSpace(company?.Name) ? "DevEx Studio" : company.Name.Trim(),
            Location: (company?.Location ?? string.Empty).Trim(),
            Industry: (company?.Industry ?? string.Empty).Trim(),
            Summary: (company?.Summary ?? string.Empty).Trim());

        var team = req.TeamContext;
        var cleanTeam = new ScenarioTeamContextDto(
            SquadName: string.IsNullOrWhiteSpace(team?.SquadName) ? "Core Engineering" : team.SquadName.Trim(),
            LeadRole: string.IsNullOrWhiteSpace(team?.LeadRole) ? "Senior .NET Engineer" : team.LeadRole.Trim(),
            TicketId: string.IsNullOrWhiteSpace(team?.TicketId) ? code : team.TicketId.Trim(),
            SprintGoal: (team?.SprintGoal ?? string.Empty).Trim());

        var cleanScripts = NormalizeTeamScripts(req.TeamScripts);

        var overview = (req.Overview ?? string.Empty).Trim();

        var requirements = (req.FunctionalRequirements ?? [])
            .Select((r, idx) => new ScenarioRequirementDto(
                Id: string.IsNullOrWhiteSpace(r.Id) ? $"FR-{idx + 1:00}" : r.Id.Trim(),
                Title: (r.Title ?? string.Empty).Trim(),
                Description: (r.Description ?? string.Empty).Trim(),
                AcceptanceCriteria: (r.AcceptanceCriteria ?? [])
                    .Select(a => (a ?? string.Empty).Trim())
                    .Where(a => a.Length > 0)
                    .ToList()))
            .Where(r => !string.IsNullOrWhiteSpace(r.Title) || !string.IsNullOrWhiteSpace(r.Description))
            .ToList();

        var constraints = (req.Constraints ?? [])
            .Select(c => (c ?? string.Empty).Trim())
            .Where(c => c.Length > 0)
            .ToList();

        var tasks = (req.Tasks ?? [])
            .Select((t, idx) => new ScenarioTaskDto(
                Id: string.IsNullOrWhiteSpace(t.Id) ? $"TASK-{idx + 1}" : t.Id.Trim(),
                Title: (t.Title ?? string.Empty).Trim(),
                Description: (t.Description ?? string.Empty).Trim(),
                AcceptanceCriteria: (t.AcceptanceCriteria ?? [])
                    .Select(a => (a ?? string.Empty).Trim())
                    .Where(a => a.Length > 0)
                    .ToList(),
                DeadlineOffsetHours: Math.Clamp(t.DeadlineOffsetHours <= 0 ? 4 : t.DeadlineOffsetHours, 1, 168),
                SortOrder: t.SortOrder > 0 ? t.SortOrder : idx + 1))
            .Where(t => !string.IsNullOrWhiteSpace(t.Title))
            .ToList();

        var starterFiles = (req.StarterFiles ?? [])
            .Select((f, idx) => new ScenarioStarterFileAuthoringDto(
                VirtualPath: (f.VirtualPath ?? string.Empty).Replace('\\', '/').Trim().TrimStart('/'),
                Content: f.Content ?? string.Empty,
                IsReadOnly: f.IsReadOnly,
                IsEntryPoint: f.IsEntryPoint,
                SortOrder: f.SortOrder > 0 ? f.SortOrder : idx + 1,
                DiskSourcePath: string.IsNullOrWhiteSpace(f.DiskSourcePath) ? null : f.DiskSourcePath.Trim()))
            .Where(f => !string.IsNullOrWhiteSpace(f.VirtualPath))
            .ToList();

        var criteria = req.EvaluationCriteria ?? new ScenarioEvaluationCriteriaDto(75, 15, 10, 75, true, []);
        var weightSum = criteria.CorrectnessWeight + criteria.BuildWeight + criteria.QualityWeight;
        if (criteria.CorrectnessWeight < 0 || criteria.BuildWeight < 0 || criteria.QualityWeight < 0 || weightSum != 100)
        {
            throw new ContentManagementException(
                $"Evaluation criteria weights must be non-negative and sum to 100 (currently {weightSum}).");
        }

        var cleanCriteria = new ScenarioEvaluationCriteriaDto(
            CorrectnessWeight: criteria.CorrectnessWeight,
            BuildWeight: criteria.BuildWeight,
            QualityWeight: criteria.QualityWeight,
            PassThreshold: Math.Clamp(criteria.PassThreshold <= 0 ? 75 : criteria.PassThreshold, 1, 100),
            RequireAllTestsPass: criteria.RequireAllTestsPass,
            CustomChecks: (criteria.CustomChecks ?? [])
                .Select(c => (c ?? string.Empty).Trim())
                .Where(c => c.Length > 0)
                .Take(12)
                .ToList());

        var runnerSpec = req.RunnerSpec ?? _runnerValidator.DefaultRunnerSpec();
        var cleanRunner = new ScenarioRunnerSpecDto(
            TargetFramework: string.IsNullOrWhiteSpace(runnerSpec.TargetFramework)
                ? RunnerSpecValidator.SupportedTargetFramework
                : runnerSpec.TargetFramework.Trim(),
            TimeoutSeconds: runnerSpec.TimeoutSeconds <= 0 ? 5 : runnerSpec.TimeoutSeconds,
            MemoryLimitMb: runnerSpec.MemoryLimitMb <= 0 ? 256 : runnerSpec.MemoryLimitMb,
            CpuLimit: string.IsNullOrWhiteSpace(runnerSpec.CpuLimit) ? "0.5" : runnerSpec.CpuLimit.Trim(),
            NetworkDisabled: runnerSpec.NetworkDisabled);

        var testSource = (req.TestSuiteSource ?? string.Empty).Trim();
        var sampleSource = (req.SampleRunnerSource ?? string.Empty).Trim();

        if (enforcePublishReadiness)
        {
            if (string.IsNullOrWhiteSpace(overview) || requirements.Count == 0)
            {
                throw new ContentManagementException(
                    "Publishing requires a project brief overview and at least one functional requirement.");
            }

            var (aligned, issues, _) = _runnerValidator.ValidateAlignment(
                starterFiles,
                testSource,
                sampleSource,
                cleanRunner);

            if (!aligned)
            {
                var firstErr = issues.FirstOrDefault(i => i.Severity == "error")?.Message
                    ?? "Scenario failed runner alignment validation.";
                throw new ContentManagementException(
                    $"Cannot publish scenario: {firstErr}",
                    StatusCodes.Status400BadRequest,
                    new { issues });
            }
        }
        else if (starterFiles.Count > 0)
        {
            // Always block path traversal / non-.cs paths even on drafts
            foreach (var f in starterFiles)
            {
                var vp = f.VirtualPath ?? string.Empty;
                if (vp.Contains("..", StringComparison.Ordinal) || !vp.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
                {
                    throw new ContentManagementException($"Invalid starter file path '{vp}'. Only safe relative .cs paths are permitted.");
                }
            }
        }

        return new NormalizedScenarioData(
            code,
            title,
            roleTrack,
            parsedDiff.Value,
            sourceType,
            req.XpReward,
            req.EstimatedMinutes,
            skills,
            cleanCompany,
            cleanTeam,
            cleanScripts,
            overview,
            requirements,
            constraints,
            tasks,
            starterFiles,
            testSource,
            sampleSource,
            cleanCriteria,
            cleanRunner,
            string.IsNullOrWhiteSpace(req.TemplateId) ? null : req.TemplateId.Trim());
    }

    private static ScenarioTeamScriptsDto? NormalizeTeamScripts(ScenarioTeamScriptsDto? raw)
    {
        if (raw is null) return null;
        static string? Clean(string? s, int max)
        {
            var t = (s ?? string.Empty).Trim();
            if (t.Length == 0) return null;
            return t.Length > max ? t[..max] : t;
        }

        var customPersonas = new List<ScenarioCustomPersonaDto>();
        var seenPersonaIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var cpIdx = 0;
        foreach (var p in raw.CustomPersonas ?? [])
        {
            var cpName = Clean(p.Name, 80);
            if (cpName is null) continue;
            cpIdx++;
            var rawId = new string((p.Id ?? string.Empty).Trim().ToLowerInvariant()
                .Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_')
                .Take(32)
                .ToArray());
            var cpId = string.IsNullOrEmpty(rawId) || !seenPersonaIds.Add(rawId)
                ? $"custom-{cpIdx}"
                : rawId;
            seenPersonaIds.Add(cpId);

            customPersonas.Add(new ScenarioCustomPersonaDto(
                Id: cpId,
                Name: cpName,
                Title: Clean(p.Title, 80) ?? "Teammate",
                KickoffMessage: Clean(p.KickoffMessage, 600)));

            if (customPersonas.Count >= 6) break;
        }

        var hints = (raw.BlockedHints ?? [])
            .Select(h => new ScenarioBlockedHintDto(
                Keywords: (h.Keywords ?? [])
                    .Select(k => (k ?? string.Empty).Trim())
                    .Where(k => k.Length > 0 && k.Length <= 40)
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .Take(10)
                    .ToList(),
                Reply: Clean(h.Reply, 500),
                SpeakerId: Clean(h.SpeakerId, 40)))
            .Where(h => h.Keywords is { Count: > 0 } && !string.IsNullOrEmpty(h.Reply))
            .Take(12)
            .ToList();

        var dto = new ScenarioTeamScriptsDto(
            PmName: Clean(raw.PmName, 80),
            PmTitle: Clean(raw.PmTitle, 80),
            LeadName: Clean(raw.LeadName, 80),
            QaName: Clean(raw.QaName, 80),
            QaTitle: Clean(raw.QaTitle, 80),
            KickoffPm: Clean(raw.KickoffPm, 600),
            KickoffLead: Clean(raw.KickoffLead, 600),
            FirstDraftSaved: Clean(raw.FirstDraftSaved, 600),
            AllTestsPassedLead: Clean(raw.AllTestsPassedLead, 600),
            BlockedHints: hints,
            CustomPersonas: customPersonas);

        var hasAny = dto.PmName is not null || dto.PmTitle is not null || dto.LeadName is not null
            || dto.QaName is not null || dto.QaTitle is not null
            || dto.KickoffPm is not null || dto.KickoffLead is not null
            || dto.FirstDraftSaved is not null || dto.AllTestsPassedLead is not null
            || hints.Count > 0 || customPersonas.Count > 0;

        return hasAny ? dto : null;
    }

    private static string SerializeTeamContext(ScenarioTeamContextDto team, ScenarioTeamScriptsDto? scripts)
    {
        var payload = new Dictionary<string, object?>
        {
            ["squadName"] = team.SquadName,
            ["leadRole"] = team.LeadRole,
            ["ticketId"] = team.TicketId,
            ["sprintGoal"] = team.SprintGoal
        };

        if (scripts is not null)
        {
            payload["teamScripts"] = scripts;
        }

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    private static string SerializeProjectBrief(
        NormalizedScenarioData data,
        string contentStatus,
        DateTimeOffset? archivedAt)
    {
        var payload = new Dictionary<string, object?>
        {
            ["overview"] = data.Overview,
            ["functionalRequirements"] = data.FunctionalRequirements,
            ["constraints"] = data.Constraints,
            ["tasks"] = data.Tasks,
            ["evaluationCriteria"] = data.EvaluationCriteria,
            ["runnerSpec"] = data.RunnerSpec,
            ["testSuiteSource"] = data.TestSuiteSource,
            ["sampleRunnerSource"] = data.SampleRunnerSource,
            ["contentStatus"] = contentStatus,
            ["archivedAt"] = archivedAt?.ToUniversalTime().ToString("O"),
            ["templateId"] = data.TemplateId
        };

        return JsonSerializer.Serialize(payload, JsonOptions);
    }

    private static string PatchBriefLifecycle(string projectBriefJson, string targetStatus, DateTimeOffset? archivedAt)
    {
        Dictionary<string, JsonElement> map;
        try
        {
            map = JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(
                string.IsNullOrWhiteSpace(projectBriefJson) ? "{}" : projectBriefJson)
                ?? new Dictionary<string, JsonElement>();
        }
        catch (JsonException)
        {
            map = new Dictionary<string, JsonElement>();
        }

        var output = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var kv in map)
        {
            output[kv.Key] = kv.Value;
        }

        output["contentStatus"] = targetStatus;
        output["archivedAt"] = archivedAt?.ToUniversalTime().ToString("O");
        return JsonSerializer.Serialize(output, JsonOptions);
    }

    private ContentScenarioSummaryDto MapSummary(ScenarioEntity entity, int enrollmentCount)
    {
        var contentStatus = ResolveContentStatus(entity);
        var archivedAt = ResolveArchivedAt(entity);

        using var briefDoc = ParseDoc(entity.ProjectBrief, "{}");
        using var filesDoc = ParseDoc(entity.StarterFiles, "[]");

        var starterCount = filesDoc.RootElement.ValueKind == JsonValueKind.Array
            ? filesDoc.RootElement.GetArrayLength()
            : 0;

        var taskCount = briefDoc.RootElement.TryGetProperty("tasks", out var tasksEl) && tasksEl.ValueKind == JsonValueKind.Array
            ? tasksEl.GetArrayLength()
            : 0;

        var inlineTests = GetString(briefDoc.RootElement, "testSuiteSource");
        var testSource = !string.IsNullOrWhiteSpace(inlineTests)
            ? inlineTests
            : _testRunner.LoadScenarioDiskAsset(entity.Code, "Tests.cs");
        var testCount = TestRunnerService.ParseTestMetadataFromSource(testSource).Count;

        return new ContentScenarioSummaryDto(
            Id: entity.Id,
            Code: entity.Code,
            Title: entity.Title,
            RoleTrack: entity.RoleTrack,
            DifficultyLevel: entity.DifficultyLevel.ToDbString(),
            SourceType: entity.SourceType.ToDbString(),
            ContentStatus: contentStatus,
            IsPublished: entity.IsPublished,
            XpReward: entity.XpReward,
            EstimatedMinutes: entity.EstimatedMinutes,
            RequiredSkills: [.. entity.RequiredSkills],
            StarterFileCount: starterCount,
            TestCaseCount: testCount,
            TaskCount: taskCount,
            EnrollmentCount: enrollmentCount,
            CreatedAt: entity.CreatedAt,
            UpdatedAt: entity.UpdatedAt,
            ArchivedAt: archivedAt);
    }

    private ContentScenarioDetailDto MapDetail(ScenarioEntity entity, int enrollmentCount)
    {
        using var companyDoc = ParseDoc(entity.CompanyContext, "{}");
        using var teamDoc = ParseDoc(entity.TeamContext, "{}");
        using var briefDoc = ParseDoc(entity.ProjectBrief, "{}");
        using var filesDoc = ParseDoc(entity.StarterFiles, "[]");

        var company = new ScenarioCompanyContextDto(
            GetString(companyDoc.RootElement, "name"),
            GetString(companyDoc.RootElement, "location"),
            GetString(companyDoc.RootElement, "industry"),
            GetString(companyDoc.RootElement, "summary"));

        var team = new ScenarioTeamContextDto(
            GetString(teamDoc.RootElement, "squadName"),
            GetString(teamDoc.RootElement, "leadRole"),
            GetString(teamDoc.RootElement, "ticketId"),
            GetString(teamDoc.RootElement, "sprintGoal"));

        var resolvedScripts = TeamEventScriptCatalog.ResolveProfile(entity, team, company);
        var teamScripts = new ScenarioTeamScriptsDto(
            PmName: resolvedScripts.ProjectManager.Name,
            PmTitle: resolvedScripts.ProjectManager.Title,
            LeadName: resolvedScripts.TechLead.Name,
            QaName: resolvedScripts.QaTester.Name,
            QaTitle: resolvedScripts.QaTester.Title,
            KickoffPm: resolvedScripts.KickoffPm,
            KickoffLead: resolvedScripts.KickoffLead,
            FirstDraftSaved: resolvedScripts.FirstDraftSaved,
            AllTestsPassedLead: resolvedScripts.AllTestsPassedLead,
            BlockedHints: resolvedScripts.BlockedHints
                .Select(h => new ScenarioBlockedHintDto(h.Keywords, h.Reply, h.SpeakerId))
                .ToList(),
            CustomPersonas: resolvedScripts.ExtraPersonas
                .Select(c => new ScenarioCustomPersonaDto(c.Id, c.Persona.Name, c.Persona.Title, c.KickoffMessage))
                .ToList());

        var parsedSpec = SpecificationHelper.Parse(briefDoc.RootElement);
        var requirements = parsedSpec.Requirements
            .Select(r => new ScenarioRequirementDto(r.Id, r.Title, r.Description, r.AcceptanceCriteria))
            .ToList();
        var constraints = parsedSpec.Constraints.Select(c => c.Rule).ToList();

        var tasks = ParseTasks(briefDoc.RootElement);
        var criteria = ParseEvaluationCriteria(briefDoc.RootElement);
        var runnerSpec = ParseRunnerSpec(briefDoc.RootElement);

        // Hydrate starter files (inline DB content first, else legacy disk file)
        var pseudoDetail = new ScenarioDetailDto(
            entity.Id, entity.Code, entity.Title, entity.RoleTrack,
            entity.DifficultyLevel.ToDbString(), entity.SourceType.ToDbString(),
            entity.XpReward, entity.EstimatedMinutes, entity.RequiredSkills,
            company, team, briefDoc.RootElement.Clone(), filesDoc.RootElement.Clone());

        var loadedFiles = _testRunner.LoadStarterFiles(pseudoDetail);
        var starterDtos = loadedFiles
            .Select(f => new ScenarioStarterFileAuthoringDto(
                f.VirtualPath, f.Content, f.IsReadOnly, f.IsEntryPoint, f.SortOrder))
            .ToList();

        var testSuiteSource = _testRunner.ResolveTestSuiteSource(pseudoDetail);
        var sampleRunnerSource = _testRunner.ResolveSampleRunnerSource(pseudoDetail);
        var parsedTests = TestRunnerService.ParseTestMetadataFromSource(testSuiteSource);

        var templateId = GetString(briefDoc.RootElement, "templateId");

        return new ContentScenarioDetailDto(
            Id: entity.Id,
            Code: entity.Code,
            Title: entity.Title,
            RoleTrack: entity.RoleTrack,
            DifficultyLevel: entity.DifficultyLevel.ToDbString(),
            SourceType: entity.SourceType.ToDbString(),
            ContentStatus: ResolveContentStatus(entity),
            IsPublished: entity.IsPublished,
            XpReward: entity.XpReward,
            EstimatedMinutes: entity.EstimatedMinutes,
            RequiredSkills: [.. entity.RequiredSkills],
            CompanyContext: company,
            TeamContext: team,
            TeamScripts: teamScripts,
            Overview: parsedSpec.Overview,
            FunctionalRequirements: requirements,
            Constraints: constraints,
            Tasks: tasks,
            StarterFiles: starterDtos,
            TestSuiteSource: testSuiteSource,
            SampleRunnerSource: sampleRunnerSource,
            ParsedTests: parsedTests,
            EvaluationCriteria: criteria,
            RunnerSpec: runnerSpec,
            TemplateId: string.IsNullOrWhiteSpace(templateId) ? null : templateId,
            EnrollmentCount: enrollmentCount,
            CreatedAt: entity.CreatedAt,
            UpdatedAt: entity.UpdatedAt,
            ArchivedAt: ResolveArchivedAt(entity));
    }

    private static string ResolveContentStatus(ScenarioEntity entity)
    {
        if (entity.IsPublished) return "published";
        using var doc = ParseDoc(entity.ProjectBrief, "{}");
        var explicitStatus = GetString(doc.RootElement, "contentStatus").ToLowerInvariant();
        return explicitStatus == "archived" ? "archived" : "draft";
    }

    private static DateTimeOffset? ResolveArchivedAt(ScenarioEntity entity)
    {
        using var doc = ParseDoc(entity.ProjectBrief, "{}");
        var raw = GetString(doc.RootElement, "archivedAt");
        return DateTimeOffset.TryParse(raw, out var parsed) ? parsed : null;
    }

    private static List<ScenarioTaskDto> ParseTasks(JsonElement briefRoot)
    {
        var list = new List<ScenarioTaskDto>();
        if (!briefRoot.TryGetProperty("tasks", out var tasksProp) || tasksProp.ValueKind != JsonValueKind.Array)
        {
            return list;
        }

        var idx = 1;
        foreach (var item in tasksProp.EnumerateArray())
        {
            if (item.ValueKind != JsonValueKind.Object) continue;
            var id = GetString(item, "id");
            var title = GetString(item, "title");
            var desc = GetString(item, "description");
            var deadline = item.TryGetProperty("deadlineOffsetHours", out var dEl) && dEl.TryGetInt32(out var d) ? d : 4;
            var sort = item.TryGetProperty("sortOrder", out var sEl) && sEl.TryGetInt32(out var s) ? s : idx;

            var criteria = new List<string>();
            if (item.TryGetProperty("acceptanceCriteria", out var acProp) && acProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var ac in acProp.EnumerateArray())
                {
                    if (ac.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(ac.GetString()))
                    {
                        criteria.Add(ac.GetString()!.Trim());
                    }
                }
            }

            list.Add(new ScenarioTaskDto(
                string.IsNullOrWhiteSpace(id) ? $"TASK-{idx}" : id,
                title,
                desc,
                criteria,
                deadline,
                sort));
            idx++;
        }

        return list;
    }

    private static ScenarioEvaluationCriteriaDto ParseEvaluationCriteria(JsonElement briefRoot)
    {
        if (briefRoot.TryGetProperty("evaluationCriteria", out var ec) && ec.ValueKind == JsonValueKind.Object)
        {
            var cw = ec.TryGetProperty("correctnessWeight", out var cEl) && cEl.TryGetInt32(out var c) ? c : 75;
            var bw = ec.TryGetProperty("buildWeight", out var bEl) && bEl.TryGetInt32(out var b) ? b : 15;
            var qw = ec.TryGetProperty("qualityWeight", out var qEl) && qEl.TryGetInt32(out var q) ? q : 10;
            var pt = ec.TryGetProperty("passThreshold", out var pEl) && pEl.TryGetInt32(out var p) ? p : 75;
            var reqAll = !ec.TryGetProperty("requireAllTestsPass", out var rEl) || rEl.ValueKind != JsonValueKind.False;

            var custom = new List<string>();
            if (ec.TryGetProperty("customChecks", out var chEl) && chEl.ValueKind == JsonValueKind.Array)
            {
                foreach (var item in chEl.EnumerateArray())
                {
                    if (item.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(item.GetString()))
                    {
                        custom.Add(item.GetString()!.Trim());
                    }
                }
            }

            return new ScenarioEvaluationCriteriaDto(cw, bw, qw, pt, reqAll, custom);
        }

        return new ScenarioEvaluationCriteriaDto(75, 15, 10, 75, true, []);
    }

    private ScenarioRunnerSpecDto ParseRunnerSpec(JsonElement briefRoot)
    {
        if (briefRoot.TryGetProperty("runnerSpec", out var rs) && rs.ValueKind == JsonValueKind.Object)
        {
            var tfm = GetString(rs, "targetFramework");
            var timeout = rs.TryGetProperty("timeoutSeconds", out var tEl) && tEl.TryGetInt32(out var t) ? t : 5;
            var mem = rs.TryGetProperty("memoryLimitMb", out var mEl) && mEl.TryGetInt32(out var m) ? m : 256;
            var cpu = GetString(rs, "cpuLimit");
            var net = !rs.TryGetProperty("networkDisabled", out var nEl) || nEl.ValueKind != JsonValueKind.False;

            return new ScenarioRunnerSpecDto(
                string.IsNullOrWhiteSpace(tfm) ? RunnerSpecValidator.SupportedTargetFramework : tfm,
                timeout,
                mem,
                string.IsNullOrWhiteSpace(cpu) ? "0.5" : cpu,
                net);
        }

        return _runnerValidator.DefaultRunnerSpec();
    }

    private static JsonDocument ParseDoc(string? json, string fallback)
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

    private static string GetString(JsonElement el, string prop) =>
        el.ValueKind == JsonValueKind.Object
        && el.TryGetProperty(prop, out var v)
        && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? string.Empty
            : string.Empty;

    [GeneratedRegex(@"^[A-Z0-9][A-Z0-9\-]{2,31}$", RegexOptions.CultureInvariant)]
    private static partial Regex ScenarioCodeRegex();
}
