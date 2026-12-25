using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;

namespace devex.Services;

public sealed class SubmissionScenarioNotFoundException(string message) : Exception(message);
public sealed class SubmissionNotFoundException(string message) : Exception(message);
public sealed class SubmissionValidationException(string message) : Exception(message);
public sealed class SubmissionPayloadTooLargeException(string message) : Exception(message);
public sealed class SubmissionConflictException(string message, string reasonCode = "archive_read_only") : Exception(message)
{
    public string ReasonCode { get; } = reasonCode;
}

/// <summary>
/// Evaluates learner C# task submissions, persists historical submission snapshots and feedback logs (FR-29),
/// and supports iterative revision, restoration, and resubmission workflows (FR-28).
/// </summary>
public sealed partial class TaskSubmissionService
{
    private const int DefaultMaxFileCount = 12;
    private const int DefaultMaxTotalCodeBytes = 131_072; // 128 KB
    private const int MaxRevisionNoteLength = 280;
    private const int MaxStoredOutputChars = 12_000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly AppDbContext _db;
    private readonly IScenarioService _scenarioService;
    private readonly ITestRunnerService _testRunnerService;
    private readonly WorkspaceDraftService _draftService;
    private readonly TeamFeedService _teamFeed;
    private readonly SimulationTaskService _taskService;
    private readonly CodeExecutionOptions _options;
    private readonly ILogger<TaskSubmissionService> _logger;

    public TaskSubmissionService(
        AppDbContext db,
        IScenarioService scenarioService,
        ITestRunnerService testRunnerService,
        WorkspaceDraftService draftService,
        TeamFeedService teamFeed,
        SimulationTaskService taskService,
        IOptions<CodeExecutionOptions> options,
        ILogger<TaskSubmissionService> logger)
    {
        _db = db;
        _scenarioService = scenarioService;
        _testRunnerService = testRunnerService;
        _draftService = draftService;
        _teamFeed = teamFeed;
        _taskService = taskService;
        _options = options.Value;
        _logger = logger;
    }

    public async Task<int> GetSubmissionCountAsync(Guid userId, Guid scenarioId, CancellationToken ct = default)
    {
        return await _db.TaskSubmissions
            .AsNoTracking()
            .CountAsync(s => s.UserId == userId && s.ScenarioId == scenarioId, ct);
    }

    public async Task<TaskSubmissionHistoryResponse?> GetHistoryAsync(
        Guid userId,
        string scenarioIdOrCode,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            return null;
        }

        return await BuildHistoryResponseAsync(userId, scenario, ct);
    }

    public async Task<TaskSubmissionDetailDto?> GetSubmissionDetailAsync(
        Guid userId,
        string scenarioIdOrCode,
        Guid submissionId,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            return null;
        }

        var entity = await _db.TaskSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.Id == submissionId && s.UserId == userId && s.ScenarioId == scenario.Id,
                ct);

        if (entity is null)
        {
            return null;
        }

        var previousScore = await _db.TaskSubmissions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.ScenarioId == scenario.Id && s.AttemptNumber < entity.AttemptNumber)
            .OrderByDescending(s => s.AttemptNumber)
            .Select(s => (int?)s.Score)
            .FirstOrDefaultAsync(ct);

        int? delta = previousScore.HasValue ? entity.Score - previousScore.Value : null;
        return MapDetail(entity, scenario.Code, delta);
    }

    public async Task<SubmitTaskResponse> SubmitAsync(
        Guid userId,
        string scenarioIdOrCode,
        SubmitTaskRequest? request,
        CancellationToken ct = default,
        bool skipTaskAutoTransition = false)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            throw new SubmissionScenarioNotFoundException("Scenario not found.");
        }

        if (request?.Files is null || request.Files.Count == 0)
        {
            throw new SubmissionValidationException("At least one C# file is required to submit.");
        }

        var enrollment = await _db.SimulationEnrollments
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.ScenarioId == scenario.Id
                     && e.Status != EnrollmentStatus.Dropped,
                ct);

        if (enrollment is not null && enrollment.Status == EnrollmentStatus.Completed)
        {
            throw new SubmissionConflictException(
                "This scenario is completed and archived in read-only mode.",
                "archive_read_only");
        }

        var autoResumed = enrollment?.Status == EnrollmentStatus.Paused;
        var resumeUpdate = await _teamFeed.ResumeIfPausedAsync(enrollment, ct);

        var revisionNote = NormalizeRevisionNote(request.RevisionNote);
        var starterFiles = _testRunnerService.LoadStarterFiles(scenario);
        var editableSnapshot = ValidateAndExtractEditableSnapshot(scenario.Code, starterFiles, request.Files);

        // Execute against predefined unit tests in the isolated sandbox
        var testResult = await _testRunnerService.RunScenarioTestsAsync(scenario, request.Files, ct);

        // Deterministic evaluation (correctness, build/runtime health, code quality & linting)
        var evaluation = EvaluateSubmission(testResult, editableSnapshot, starterFiles, scenario.ProjectBrief);

        var enrollmentId = enrollment?.Id;

        // Resolve parent submission lineage
        Guid? validatedParentId = null;
        if (request.ParentSubmissionId.HasValue)
        {
            var validParent = await _db.TaskSubmissions
                .AsNoTracking()
                .AnyAsync(
                    s => s.Id == request.ParentSubmissionId.Value
                         && s.UserId == userId
                         && s.ScenarioId == scenario.Id,
                    ct);
            if (validParent)
            {
                validatedParentId = request.ParentSubmissionId.Value;
            }
        }

        var latestPrior = await _db.TaskSubmissions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.ScenarioId == scenario.Id)
            .OrderByDescending(s => s.AttemptNumber)
            .Select(s => new { s.Id, s.AttemptNumber, s.Score })
            .FirstOrDefaultAsync(ct);

        var parentSubmissionId = validatedParentId ?? latestPrior?.Id;
        var nextAttempt = (latestPrior?.AttemptNumber ?? 0) + 1;
        int? scoreDelta = latestPrior is not null ? evaluation.Score - latestPrior.Score : null;

        var snapshotJson = JsonSerializer.Serialize(editableSnapshot, JsonOptions);
        var feedbackJson = JsonSerializer.Serialize(evaluation.Feedback, JsonOptions);
        var now = DateTimeOffset.UtcNow;

        TaskSubmissionEntity entity = CreateEntity(
            userId,
            scenario.Id,
            enrollmentId,
            nextAttempt,
            parentSubmissionId,
            revisionNote,
            evaluation,
            testResult,
            snapshotJson,
            feedbackJson,
            now);

        for (var attempt = 0; attempt < 2; attempt++)
        {
            _db.TaskSubmissions.Add(entity);
            try
            {
                await _db.SaveChangesAsync(ct);
                break;
            }
            catch (DbUpdateException ex) when (
                attempt == 0 &&
                ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                _db.Entry(entity).State = EntityState.Detached;
                var refreshedLatest = await _db.TaskSubmissions
                    .AsNoTracking()
                    .Where(s => s.UserId == userId && s.ScenarioId == scenario.Id)
                    .OrderByDescending(s => s.AttemptNumber)
                    .Select(s => new { s.Id, s.AttemptNumber, s.Score })
                    .FirstOrDefaultAsync(ct);

                nextAttempt = (refreshedLatest?.AttemptNumber ?? 0) + 1;
                parentSubmissionId = validatedParentId ?? refreshedLatest?.Id;
                scoreDelta = refreshedLatest is not null ? evaluation.Score - refreshedLatest.Score : null;

                entity = CreateEntity(
                    userId,
                    scenario.Id,
                    enrollmentId,
                    nextAttempt,
                    parentSubmissionId,
                    revisionNote,
                    evaluation,
                    testResult,
                    snapshotJson,
                    feedbackJson,
                    DateTimeOffset.UtcNow);
            }
        }

        // Keep server workspace draft aligned with the submitted code
        try
        {
            var draftFiles = editableSnapshot
                .Select(f => new WorkspaceDraftFileInput(f.Path, f.Content, f.Language))
                .ToList();
            await _draftService.SaveDraftAsync(
                userId,
                scenario.Code,
                new SaveWorkspaceDraftRequest(draftFiles, "csharp"),
                ct,
                triggerTaskTransition: false);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Submitted attempt {Attempt} saved, but draft sync failed for {Scenario}.",
                entity.AttemptNumber, scenario.Code);
        }

        if (!skipTaskAutoTransition && enrollment is not null)
        {
            try
            {
                var scenarioEntity = await _db.Scenarios
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == scenario.Id, ct);
                if (scenarioEntity is not null)
                {
                    await _taskService.AutoTransitionOnSubmissionAsync(
                        userId,
                        enrollment,
                        scenarioEntity,
                        entity.AttemptNumber,
                        ct);
                }
            }
            catch (Exception ex)
            {
                _logger.LogWarning(ex, "Task auto-transition failed after submission for {Scenario}.", scenario.Code);
            }
        }

        TeamUpdateNotificationDto? teamUpdate = null;
        try
        {
            teamUpdate = await _teamFeed.TryTriggerTestRunResultAsync(userId, scenario, testResult, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Team feed trigger failed after submission for {Scenario}.", scenario.Code);
        }

        teamUpdate ??= resumeUpdate;

        var detail = MapDetail(entity, scenario.Code, scoreDelta);
        var history = await BuildHistoryResponseAsync(userId, scenario, ct);
        return new SubmitTaskResponse(detail, history, teamUpdate);
    }

    public async Task<RestoreSubmissionResponse> RestoreSubmissionAsync(
        Guid userId,
        string scenarioIdOrCode,
        Guid submissionId,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            throw new SubmissionScenarioNotFoundException("Scenario not found.");
        }

        var enrollment = await _db.SimulationEnrollments
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.ScenarioId == scenario.Id
                     && e.Status != EnrollmentStatus.Dropped,
                ct);

        if (enrollment is not null && enrollment.Status == EnrollmentStatus.Completed)
        {
            throw new SubmissionConflictException(
                "This scenario is completed and archived in read-only mode.",
                "archive_read_only");
        }

        await _teamFeed.ResumeIfPausedAsync(enrollment, ct);

        var entity = await _db.TaskSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.Id == submissionId && s.UserId == userId && s.ScenarioId == scenario.Id,
                ct);

        if (entity is null)
        {
            throw new SubmissionNotFoundException("Submission attempt not found.");
        }

        var snapshot = DeserializeCodeSnapshot(entity.CodeSnapshotJson);
        if (snapshot.Count == 0)
        {
            throw new SubmissionValidationException("This submission does not contain any editable files to restore.");
        }

        var draftRequest = new SaveWorkspaceDraftRequest(
            snapshot.Select(f => new WorkspaceDraftFileInput(f.Path, f.Content, f.Language)).ToList(),
            "csharp");

        var saved = await _draftService.SaveDraftAsync(userId, scenario.Code, draftRequest, ct);

        return new RestoreSubmissionResponse(
            Restored: true,
            SubmissionId: entity.Id,
            AttemptNumber: entity.AttemptNumber,
            ScenarioCode: scenario.Code,
            Files: snapshot,
            UpdatedAt: saved.UpdatedAt);
    }

    private async Task<TaskSubmissionHistoryResponse> BuildHistoryResponseAsync(
        Guid userId,
        ScenarioDetailDto scenario,
        CancellationToken ct)
    {
        var rows = await _db.TaskSubmissions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.ScenarioId == scenario.Id)
            .OrderBy(s => s.AttemptNumber)
            .ToListAsync(ct);

        var summaries = new List<TaskSubmissionSummaryDto>(rows.Count);
        int? previousScore = null;
        foreach (var row in rows)
        {
            int? delta = previousScore.HasValue ? row.Score - previousScore.Value : null;
            previousScore = row.Score;

            var snapshot = DeserializeCodeSnapshot(row.CodeSnapshotJson);
            var feedback = DeserializeFeedback(row.FeedbackJson);

            summaries.Add(new TaskSubmissionSummaryDto(
                Id: row.Id,
                AttemptNumber: row.AttemptNumber,
                ParentSubmissionId: row.ParentSubmissionId,
                RevisionNote: row.RevisionNote,
                Status: row.Status,
                Score: row.Score,
                ScoreDelta: delta,
                Rating: row.Rating,
                Compiled: row.Compiled,
                TimedOut: row.TimedOut,
                MemoryExceeded: row.MemoryExceeded,
                PassedTests: row.PassedTests,
                TotalTests: row.TotalTests,
                CompileMs: row.CompileMs,
                ExecutionMs: row.ExecutionMs,
                FileCount: snapshot.Count,
                FeedbackSummary: feedback.Summary,
                CreatedAt: row.CreatedAt.ToUniversalTime()));
        }

        summaries.Reverse(); // Newest attempt first

        int? bestScore = rows.Count > 0 ? rows.Max(r => r.Score) : null;
        var latest = rows.Count > 0 ? rows[^1] : null;
        var hasPassed = rows.Any(r => string.Equals(r.Status, TaskSubmissionConstants.Statuses.Passed, StringComparison.Ordinal));

        return new TaskSubmissionHistoryResponse(
            ScenarioId: scenario.Id,
            ScenarioCode: scenario.Code,
            TotalAttempts: rows.Count,
            BestScore: bestScore,
            LatestScore: latest?.Score,
            LatestStatus: latest?.Status,
            HasPassed: hasPassed,
            Submissions: summaries);
    }

    private static TaskSubmissionEntity CreateEntity(
        Guid userId,
        Guid scenarioId,
        Guid? enrollmentId,
        int attemptNumber,
        Guid? parentSubmissionId,
        string? revisionNote,
        EvaluationOutcome evaluation,
        TestRunResponse testResult,
        string snapshotJson,
        string feedbackJson,
        DateTimeOffset now)
    {
        var totalTests = Math.Max(0, testResult.TotalCount);
        var passedTests = Math.Clamp(testResult.PassedCount, 0, totalTests);

        return new TaskSubmissionEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ScenarioId = scenarioId,
            EnrollmentId = enrollmentId,
            AttemptNumber = attemptNumber,
            ParentSubmissionId = parentSubmissionId,
            RevisionNote = revisionNote,
            Status = evaluation.Status,
            Score = evaluation.Score,
            Rating = evaluation.Rating,
            Compiled = testResult.Compiled,
            TimedOut = testResult.TimedOut,
            MemoryExceeded = testResult.MemoryExceeded,
            PassedTests = passedTests,
            TotalTests = totalTests,
            CompileMs = Math.Max(0, testResult.CompileMs),
            ExecutionMs = Math.Max(0, testResult.ExecutionMs),
            CodeSnapshotJson = snapshotJson,
            FeedbackJson = feedbackJson,
            CreatedAt = now,
            UpdatedAt = now
        };
    }

    private IReadOnlyList<SubmissionCodeFileDto> ValidateAndExtractEditableSnapshot(
        string scenarioCode,
        IReadOnlyList<WorkspaceFileDto> starterFiles,
        IReadOnlyList<CodeFileInput> submittedFiles)
    {
        var maxFileCount = Math.Max(DefaultMaxFileCount, _options.MaxFileCount);
        if (submittedFiles.Count > maxFileCount)
        {
            throw new SubmissionValidationException($"Too many workspace files (max {maxFileCount}).");
        }

        var starterByPath = starterFiles.ToDictionary(f => f.VirtualPath, f => f, StringComparer.OrdinalIgnoreCase);
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var editableFiles = new List<(WorkspaceFileDto Starter, string Content)>();
        var maxTotalBytes = Math.Max(DefaultMaxTotalCodeBytes, _options.MaxTotalCodeBytes);
        long totalBytes = 0;

        foreach (var file in submittedFiles)
        {
            var normalizedPath = NormalizeVirtualPath(file.Path);
            if (!seenPaths.Add(normalizedPath))
            {
                throw new SubmissionValidationException($"Duplicate file path: '{normalizedPath}'.");
            }

            if (!starterByPath.TryGetValue(normalizedPath, out var starter))
            {
                throw new SubmissionValidationException(
                    $"Unknown workspace file '{file.Path}' for scenario '{scenarioCode}'.");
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
                throw new SubmissionPayloadTooLargeException(
                    $"Submission exceeds the maximum allowed size of {maxTotalBytes / 1024} KB.");
            }

            editableFiles.Add((starter, content));
        }

        if (editableFiles.Count == 0)
        {
            throw new SubmissionValidationException("At least one editable C# file is required to submit.");
        }

        return editableFiles
            .OrderBy(x => x.Starter.SortOrder)
            .ThenBy(x => x.Starter.VirtualPath, StringComparer.OrdinalIgnoreCase)
            .Select(x => new SubmissionCodeFileDto(x.Starter.VirtualPath, x.Content, "csharp"))
            .ToList();
    }

    private static (int CorrectnessMax, int BuildMax, int QualityMax, int PassThreshold, bool RequireAllTestsPass)
        ResolveCriteriaWeights(JsonElement projectBrief)
    {
        if (projectBrief.ValueKind == JsonValueKind.Object
            && projectBrief.TryGetProperty("evaluationCriteria", out var ec)
            && ec.ValueKind == JsonValueKind.Object)
        {
            var cw = ec.TryGetProperty("correctnessWeight", out var cEl) && cEl.TryGetInt32(out var c) ? c : 75;
            var bw = ec.TryGetProperty("buildWeight", out var bEl) && bEl.TryGetInt32(out var b) ? b : 15;
            var qw = ec.TryGetProperty("qualityWeight", out var qEl) && qEl.TryGetInt32(out var q) ? q : 10;
            var pt = ec.TryGetProperty("passThreshold", out var pEl) && pEl.TryGetInt32(out var p) ? Math.Clamp(p, 1, 100) : 75;
            var reqAll = !ec.TryGetProperty("requireAllTestsPass", out var rEl)
                         || rEl.ValueKind != JsonValueKind.False;

            if (cw >= 0 && bw >= 0 && qw >= 0 && cw + bw + qw == 100)
            {
                return (cw, bw, qw, pt, reqAll);
            }
        }

        return (75, 15, 10, 75, true);
    }

    private static EvaluationOutcome EvaluateSubmission(
        TestRunResponse testResult,
        IReadOnlyList<SubmissionCodeFileDto> editableFiles,
        IReadOnlyList<WorkspaceFileDto> starterFiles,
        JsonElement projectBrief)
    {
        var (correctnessMax, buildMax, qualityMax, passThreshold, requireAllTestsPass) =
            ResolveCriteriaWeights(projectBrief);

        var entryPaths = starterFiles
            .Where(f => f.IsEntryPoint)
            .Select(f => f.VirtualPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var diagnostics = testResult.Diagnostics ?? [];
        var warningDiagnostics = diagnostics
            .Where(d => string.Equals(d.Severity, "warning", StringComparison.OrdinalIgnoreCase))
            .ToList();
        var errorDiagnostics = diagnostics
            .Where(d => !string.Equals(d.Severity, "warning", StringComparison.OrdinalIgnoreCase))
            .ToList();

        var qualityChecks = RunQualityChecks(editableFiles, entryPaths, warningDiagnostics);
        var qualityPenalty = qualityChecks.Sum(q => q.Severity switch
        {
            "error" => 4,
            "warning" => 2,
            _ => 1
        });

        int correctnessScore;
        int buildScore;
        int qualityScore;
        string status;
        string summary;

        if (!testResult.Compiled)
        {
            correctnessScore = 0;
            buildScore = 0;
            qualityScore = 0;
            status = TaskSubmissionConstants.Statuses.CompileError;
            summary = errorDiagnostics.Count > 0
                ? $"Build failed with {errorDiagnostics.Count} compiler error{(errorDiagnostics.Count == 1 ? "" : "s")}. Fix the compilation errors and resubmit."
                : "Build failed before unit tests could execute. Review compiler output and resubmit.";
        }
        else if (testResult.TimedOut || testResult.MemoryExceeded)
        {
            correctnessScore = 0;
            buildScore = 0;
            qualityScore = Math.Clamp(qualityMax - qualityPenalty, 0, qualityMax);
            status = TaskSubmissionConstants.Statuses.RuntimeError;
            summary = testResult.TimedOut
                ? "Execution exceeded the 5-second sandbox time limit. Optimize loops or recursion and resubmit."
                : "Execution exceeded the sandbox memory limit. Reduce allocations and resubmit.";
        }
        else
        {
            var total = Math.Max(0, testResult.TotalCount);
            var passed = Math.Clamp(testResult.PassedCount, 0, total);
            correctnessScore = total > 0
                ? (int)Math.Round((double)correctnessMax * passed / total, MidpointRounding.AwayFromZero)
                : 0;
            buildScore = warningDiagnostics.Count == 0
                ? buildMax
                : (int)Math.Round(buildMax * (2.0 / 3.0), MidpointRounding.AwayFromZero);
            qualityScore = Math.Clamp(qualityMax - qualityPenalty, 0, qualityMax);

            var provisionalScore = Math.Clamp(correctnessScore + buildScore + qualityScore, 0, 100);
            var meetsPass = total > 0
                && (requireAllTestsPass ? passed == total : provisionalScore >= passThreshold);

            if (meetsPass)
            {
                status = TaskSubmissionConstants.Statuses.Passed;
                summary = qualityChecks.Count == 0
                    ? $"All {total} unit tests passed with a clean build and no code quality issues."
                    : $"Passing submission ({passed}/{total} tests passed)! Consider addressing {qualityChecks.Count} code quality note{(qualityChecks.Count == 1 ? "" : "s")} in a polish revision.";
            }
            else if (total == 0)
            {
                status = TaskSubmissionConstants.Statuses.NeedsRevision;
                summary = "Your code compiled, but no unit tests are configured for this scenario yet.";
            }
            else
            {
                status = TaskSubmissionConstants.Statuses.NeedsRevision;
                var failed = Math.Max(0, total - passed);
                summary = $"{passed} of {total} unit tests passed ({failed} failed). Review the failed assertions below, revise your code, and resubmit.";
            }
        }

        var totalScore = Math.Clamp(correctnessScore + buildScore + qualityScore, 0, 100);
        var rating = !testResult.Compiled
            ? TaskSubmissionConstants.Ratings.BuildFailed
            : totalScore switch
            {
                >= 90 => TaskSubmissionConstants.Ratings.Excellent,
                >= 75 => TaskSubmissionConstants.Ratings.Strong,
                >= 50 => TaskSubmissionConstants.Ratings.NeedsRevision,
                _ => TaskSubmissionConstants.Ratings.Incomplete
            };

        var criteria = new List<SubmissionCriterionDto>
        {
            new(
                Id: "correctness",
                Label: "Test Correctness",
                EarnedPoints: correctnessScore,
                MaxPoints: correctnessMax,
                Status: !testResult.Compiled || testResult.TimedOut || testResult.MemoryExceeded
                    ? "fail"
                    : (testResult.TotalCount > 0 && testResult.PassedCount == testResult.TotalCount ? "pass" : "partial"),
                Detail: !testResult.Compiled
                    ? "Skipped due to compilation errors."
                    : $"{testResult.PassedCount}/{testResult.TotalCount} predefined test cases passed."),
            new(
                Id: "build",
                Label: "Build & Runtime",
                EarnedPoints: buildScore,
                MaxPoints: buildMax,
                Status: buildScore == buildMax ? "pass" : (buildScore > 0 ? "partial" : "fail"),
                Detail: !testResult.Compiled
                    ? $"{Math.Max(1, errorDiagnostics.Count)} compiler error(s)."
                    : testResult.TimedOut
                        ? "Timed out during sandbox execution."
                        : testResult.MemoryExceeded
                            ? "Exceeded memory cap."
                            : warningDiagnostics.Count > 0
                                ? $"Compiled with {warningDiagnostics.Count} warning(s)."
                                : "Clean compilation and stable runtime."),
            new(
                Id: "quality",
                Label: "Code Quality & Linting",
                EarnedPoints: qualityScore,
                MaxPoints: qualityMax,
                Status: !testResult.Compiled ? "fail" : (qualityScore >= Math.Max(1, qualityMax - 2) ? "pass" : "partial"),
                Detail: !testResult.Compiled
                    ? "Fix build errors to complete static quality scoring."
                    : qualityChecks.Count == 0
                        ? "No linting or maintainability issues detected."
                        : $"{qualityChecks.Count} code quality finding{(qualityChecks.Count == 1 ? "" : "s")} flagged.")
        };

        var improvements = BuildImprovements(testResult, errorDiagnostics, qualityChecks);

        var feedback = new SubmissionFeedbackLogDto(
            Summary: summary,
            Criteria: criteria,
            Tests: testResult.Tests ?? [],
            Diagnostics: diagnostics,
            QualityChecks: qualityChecks,
            Improvements: improvements,
            Stdout: TruncateOutput(testResult.Stdout),
            Stderr: TruncateOutput(testResult.Stderr));

        return new EvaluationOutcome(status, totalScore, rating, feedback);
    }

    private static List<SubmissionQualityCheckDto> RunQualityChecks(
        IReadOnlyList<SubmissionCodeFileDto> editableFiles,
        HashSet<string> entryPaths,
        IReadOnlyList<CompilerDiagnosticDto> warningDiagnostics)
    {
        var checks = new List<SubmissionQualityCheckDto>();

        foreach (var warn in warningDiagnostics.Take(5))
        {
            checks.Add(new SubmissionQualityCheckDto(
                Severity: "warning",
                Rule: string.IsNullOrWhiteSpace(warn.Code) ? "CS-WARN" : warn.Code,
                Message: warn.Message,
                FilePath: warn.File,
                Line: warn.Line > 0 ? warn.Line : null));
        }

        foreach (var file in editableFiles)
        {
            var content = file.Content ?? string.Empty;
            var lines = content.Split('\n');

            if (EmptyCatchRegex().IsMatch(content))
            {
                checks.Add(new SubmissionQualityCheckDto(
                    Severity: "warning",
                    Rule: "DX001",
                    Message: "Avoid empty catch blocks that silently swallow exceptions.",
                    FilePath: file.Path));
            }

            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                if (TodoCommentRegex().IsMatch(line))
                {
                    checks.Add(new SubmissionQualityCheckDto(
                        Severity: "info",
                        Rule: "DX002",
                        Message: "Resolve or remove leftover TODO/FIXME comment before final submission.",
                        FilePath: file.Path,
                        Line: i + 1));
                    break;
                }
            }

            if (!entryPaths.Contains(file.Path))
            {
                for (var i = 0; i < lines.Length; i++)
                {
                    if (lines[i].Contains("Console.WriteLine", StringComparison.Ordinal))
                    {
                        checks.Add(new SubmissionQualityCheckDto(
                            Severity: "info",
                            Rule: "DX003",
                            Message: "Remove debug Console.WriteLine statements from service/model code.",
                            FilePath: file.Path,
                            Line: i + 1));
                        break;
                    }
                }
            }

            var longLineIndex = Array.FindIndex(lines, l => l.TrimEnd('\r').Length > 140);
            if (longLineIndex >= 0)
            {
                checks.Add(new SubmissionQualityCheckDto(
                    Severity: "info",
                    Rule: "DX004",
                    Message: "Line exceeds 140 characters; consider wrapping for readability.",
                    FilePath: file.Path,
                    Line: longLineIndex + 1));
            }
        }

        return checks.Take(10).ToList();
    }

    private static List<string> BuildImprovements(
        TestRunResponse testResult,
        IReadOnlyList<CompilerDiagnosticDto> errorDiagnostics,
        IReadOnlyList<SubmissionQualityCheckDto> qualityChecks)
    {
        var items = new List<string>();

        if (!testResult.Compiled)
        {
            foreach (var err in errorDiagnostics.Take(3))
            {
                items.Add($"Fix {err.Code} in {err.File} (line {err.Line}): {err.Message}");
            }

            if (items.Count == 0)
            {
                items.Add("Resolve the C# compilation errors shown in the Problems tab before resubmitting.");
            }

            return items;
        }

        if (testResult.TimedOut)
        {
            items.Add("Check for infinite loops or expensive nested iterations causing the 5-second timeout.");
        }

        if (testResult.MemoryExceeded)
        {
            items.Add("Reduce large in-memory allocations or unbounded collections.");
        }

        var failedTests = (testResult.Tests ?? []).Where(t => !t.Passed).Take(4).ToList();
        foreach (var failed in failedTests)
        {
            var reason = string.IsNullOrWhiteSpace(failed.Message)
                ? "Review acceptance criteria for this test case."
                : failed.Message;
            items.Add($"{failed.Id} ({failed.Name}): {reason}");
        }

        foreach (var check in qualityChecks.Where(q => q.Severity is "warning" or "error").Take(2))
        {
            var loc = string.IsNullOrWhiteSpace(check.FilePath)
                ? string.Empty
                : check.Line.HasValue
                    ? $" ({check.FilePath}:{check.Line})"
                    : $" ({check.FilePath})";
            items.Add($"Quality [{check.Rule}]{loc}: {check.Message}");
        }

        return items;
    }

    private static TaskSubmissionDetailDto MapDetail(
        TaskSubmissionEntity entity,
        string scenarioCode,
        int? scoreDelta)
    {
        return new TaskSubmissionDetailDto(
            Id: entity.Id,
            ScenarioId: entity.ScenarioId,
            ScenarioCode: scenarioCode,
            AttemptNumber: entity.AttemptNumber,
            ParentSubmissionId: entity.ParentSubmissionId,
            RevisionNote: entity.RevisionNote,
            Status: entity.Status,
            Score: entity.Score,
            ScoreDelta: scoreDelta,
            Rating: entity.Rating,
            Compiled: entity.Compiled,
            TimedOut: entity.TimedOut,
            MemoryExceeded: entity.MemoryExceeded,
            PassedTests: entity.PassedTests,
            TotalTests: entity.TotalTests,
            CompileMs: entity.CompileMs,
            ExecutionMs: entity.ExecutionMs,
            CodeSnapshot: DeserializeCodeSnapshot(entity.CodeSnapshotJson),
            Feedback: DeserializeFeedback(entity.FeedbackJson),
            CreatedAt: entity.CreatedAt.ToUniversalTime());
    }

    private static IReadOnlyList<SubmissionCodeFileDto> DeserializeCodeSnapshot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        try
        {
            return JsonSerializer.Deserialize<List<SubmissionCodeFileDto>>(json, JsonOptions) ?? [];
        }
        catch
        {
            return [];
        }
    }

    private static SubmissionFeedbackLogDto DeserializeFeedback(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return EmptyFeedback();
        }

        try
        {
            return JsonSerializer.Deserialize<SubmissionFeedbackLogDto>(json, JsonOptions) ?? EmptyFeedback();
        }
        catch
        {
            return EmptyFeedback();
        }
    }

    private static SubmissionFeedbackLogDto EmptyFeedback() =>
        new(
            Summary: "Submission evaluated.",
            Criteria: [],
            Tests: [],
            Diagnostics: [],
            QualityChecks: [],
            Improvements: [],
            Stdout: string.Empty,
            Stderr: string.Empty);

    private static string? NormalizeRevisionNote(string? rawNote)
    {
        if (string.IsNullOrWhiteSpace(rawNote))
        {
            return null;
        }

        var trimmed = rawNote.Trim();
        if (trimmed.Length > MaxRevisionNoteLength)
        {
            throw new SubmissionValidationException(
                $"Revision note cannot exceed {MaxRevisionNoteLength} characters.");
        }

        return trimmed;
    }

    private static string NormalizeVirtualPath(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            throw new SubmissionValidationException("File path cannot be empty.");
        }

        var cleaned = rawPath.Replace('\\', '/').Trim().TrimStart('/');
        if (cleaned.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(cleaned))
        {
            throw new SubmissionValidationException($"Invalid file path: '{rawPath}'.");
        }

        var segments = cleaned.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 ||
            segments.Any(s => s is "." or ".." || s.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0))
        {
            throw new SubmissionValidationException($"Invalid file path: '{rawPath}'.");
        }

        return string.Join('/', segments);
    }

    private static string TruncateOutput(string? raw)
    {
        if (string.IsNullOrEmpty(raw))
        {
            return string.Empty;
        }

        return raw.Length <= MaxStoredOutputChars
            ? raw
            : raw[..MaxStoredOutputChars] + "\n... (output truncated)";
    }

    private sealed record EvaluationOutcome(
        string Status,
        int Score,
        string Rating,
        SubmissionFeedbackLogDto Feedback);

    [GeneratedRegex(@"catch\s*(\([^)]*\))?\s*\{\s*\}", RegexOptions.Multiline)]
    private static partial Regex EmptyCatchRegex();

    [GeneratedRegex(@"//\s*(TODO|FIXME|HACK)\b", RegexOptions.IgnoreCase)]
    private static partial Regex TodoCommentRegex();
}
