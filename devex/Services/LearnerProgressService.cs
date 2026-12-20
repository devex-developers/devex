using System.Text.Json;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;

namespace devex.Services;

/// <summary>
/// Aggregates learner simulation progress, active/paused/completed summaries (FR-32),
/// and completed simulation drill-down results with attempt history, feedback, code snapshots,
/// and simulated PR review outcomes (FR-33).
/// </summary>
public sealed class LearnerProgressService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly AppDbContext _db;

    public LearnerProgressService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<LearnerProgressDashboardDto> GetDashboardProgressAsync(
        Guid userId,
        CancellationToken ct = default)
    {
        var publishedStats = await _db.Scenarios
            .AsNoTracking()
            .Where(s => s.IsPublished)
            .GroupBy(_ => 1)
            .Select(g => new
            {
                Count = g.Count(),
                TotalXp = g.Sum(s => s.XpReward)
            })
            .FirstOrDefaultAsync(ct);

        var totalPublished = publishedStats?.Count ?? 0;
        var totalPossibleXp = publishedStats?.TotalXp ?? 0;

        var enrollments = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .Where(e => e.UserId == userId && e.Status != EnrollmentStatus.Dropped && e.Scenario != null)
            .OrderByDescending(e => e.UpdatedAt)
            .ToListAsync(ct);

        if (enrollments.Count == 0)
        {
            var emptyOverview = new LearnerProgressOverviewDto(
                ActiveCount: 0,
                PausedCount: 0,
                InProgressCount: 0,
                CompletedCount: 0,
                TotalPublishedScenarios: totalPublished,
                CompletionRatePercent: 0,
                EarnedXp: 0,
                TotalPossibleXp: totalPossibleXp,
                TotalSubmissions: 0,
                PassedSubmissions: 0,
                CompletedAverageScore: null,
                OverallAverageScore: null,
                HighestScore: null,
                TotalElapsedSeconds: 0);

            return new LearnerProgressDashboardDto(emptyOverview, [], []);
        }

        var scenarioIds = enrollments.Select(e => e.ScenarioId).Distinct().ToList();

        // Lightweight projection — avoids fetching CodeSnapshotJson / FeedbackJson for list view.
        var submissionRows = await _db.TaskSubmissions
            .AsNoTracking()
            .Where(s => s.UserId == userId && scenarioIds.Contains(s.ScenarioId))
            .OrderBy(s => s.AttemptNumber)
            .Select(s => new SubmissionLightRow(
                s.ScenarioId,
                s.AttemptNumber,
                s.Status,
                s.Score,
                s.Rating,
                s.PassedTests,
                s.TotalTests,
                s.CreatedAt))
            .ToListAsync(ct);

        var submissionsByScenario = submissionRows
            .GroupBy(s => s.ScenarioId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var prRows = await _db.SimulatedPullRequests
            .AsNoTracking()
            .Where(p => p.UserId == userId && scenarioIds.Contains(p.ScenarioId))
            .Select(p => new PullRequestLightRow(
                p.ScenarioId,
                p.PrNumber,
                p.Status,
                p.PushCount,
                p.MergedAt,
                p.UpdatedAt))
            .ToListAsync(ct);

        var prByScenario = prRows.ToDictionary(p => p.ScenarioId);

        var draftDatesByScenario = await _db.WorkspaceCodeDrafts
            .AsNoTracking()
            .Where(d => d.UserId == userId && scenarioIds.Contains(d.ScenarioId))
            .GroupBy(d => d.ScenarioId)
            .Select(g => new { ScenarioId = g.Key, LastUpdatedAt = g.Max(d => d.UpdatedAt) })
            .ToDictionaryAsync(x => x.ScenarioId, x => x.LastUpdatedAt, ct);

        var now = DateTimeOffset.UtcNow;
        var items = new List<LearnerSimulationProgressItemDto>(enrollments.Count);

        foreach (var enrollment in enrollments)
        {
            if (enrollment.Scenario is null)
            {
                continue;
            }

            var subs = submissionsByScenario.GetValueOrDefault(enrollment.ScenarioId);
            prByScenario.TryGetValue(enrollment.ScenarioId, out var pr);
            var hasDraft = draftDatesByScenario.TryGetValue(enrollment.ScenarioId, out var lastDraftAt);

            items.Add(BuildProgressItem(
                enrollment,
                enrollment.Scenario,
                subs,
                pr,
                hasDraft,
                hasDraft ? lastDraftAt : null,
                now));
        }

        var inProgress = items
            .Where(i => i.EnrollmentStatus is "active" or "paused")
            .OrderByDescending(i => i.EnrollmentStatus == "active")
            .ThenByDescending(i => i.LastActivityAt)
            .ToList();

        var completed = items
            .Where(i => i.EnrollmentStatus == "completed")
            .OrderByDescending(i => i.CompletedAt ?? i.LastActivityAt)
            .ToList();

        var activeCount = inProgress.Count(i => i.EnrollmentStatus == "active");
        var pausedCount = inProgress.Count(i => i.EnrollmentStatus == "paused");
        var completedCount = completed.Count;
        var denominatorScenarios = Math.Max(totalPublished, completedCount);
        var completionRate = denominatorScenarios > 0
            ? (int)Math.Round(100.0 * completedCount / denominatorScenarios, MidpointRounding.AwayFromZero)
            : 0;
        var earnedXp = completed.Sum(i => i.XpReward);
        var totalSubmissions = submissionRows.Count;
        var passedSubmissions = submissionRows.Count(s =>
            string.Equals(s.Status, TaskSubmissionConstants.Statuses.Passed, StringComparison.Ordinal));

        var completedScores = completed
            .Where(i => i.BestScore.HasValue)
            .Select(i => i.BestScore!.Value)
            .ToList();

        var allEvaluatedScores = items
            .Where(i => i.BestScore.HasValue)
            .Select(i => i.BestScore!.Value)
            .ToList();

        double? completedAvg = completedScores.Count > 0
            ? Math.Round(completedScores.Average(), 1, MidpointRounding.AwayFromZero)
            : null;

        double? overallAvg = allEvaluatedScores.Count > 0
            ? Math.Round(allEvaluatedScores.Average(), 1, MidpointRounding.AwayFromZero)
            : null;

        int? highestScore = submissionRows.Count > 0
            ? submissionRows.Max(s => s.Score)
            : null;

        var totalElapsed = items.Sum(i => i.ElapsedSeconds);

        var overview = new LearnerProgressOverviewDto(
            ActiveCount: activeCount,
            PausedCount: pausedCount,
            InProgressCount: inProgress.Count,
            CompletedCount: completedCount,
            TotalPublishedScenarios: denominatorScenarios,
            CompletionRatePercent: Math.Clamp(completionRate, 0, 100),
            EarnedXp: earnedXp,
            TotalPossibleXp: totalPossibleXp,
            TotalSubmissions: totalSubmissions,
            PassedSubmissions: passedSubmissions,
            CompletedAverageScore: completedAvg,
            OverallAverageScore: overallAvg,
            HighestScore: highestScore,
            TotalElapsedSeconds: totalElapsed);

        return new LearnerProgressDashboardDto(overview, inProgress, completed);
    }

    public async Task<CompletedResultLookup> GetCompletedSimulationResultAsync(
        Guid userId,
        string scenarioCode,
        Guid? attemptId = null,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scenarioCode))
        {
            return new CompletedResultLookup(CompletedResultLookupStatus.NotFound);
        }

        var normalized = scenarioCode.Trim().ToUpperInvariant();
        var enrollment = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.Status != EnrollmentStatus.Dropped
                     && e.Scenario != null
                     && e.Scenario.Code.ToUpper() == normalized,
                ct);

        if (enrollment?.Scenario is null)
        {
            return new CompletedResultLookup(CompletedResultLookupStatus.NotFound);
        }

        var scenario = enrollment.Scenario;
        if (enrollment.Status != EnrollmentStatus.Completed)
        {
            return new CompletedResultLookup(
                CompletedResultLookupStatus.NotCompleted,
                ScenarioCode: scenario.Code,
                ScenarioTitle: scenario.Title);
        }

        // Lightweight projection to avoid loading CodeSnapshotJson and FeedbackJson for every historical attempt.
        var submissions = await _db.TaskSubmissions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.ScenarioId == scenario.Id)
            .OrderBy(s => s.AttemptNumber)
            .Select(s => new SubmissionSummaryRow(
                s.Id,
                s.ScenarioId,
                s.AttemptNumber,
                s.ParentSubmissionId,
                s.RevisionNote,
                s.Status,
                s.Score,
                s.Rating,
                s.Compiled,
                s.TimedOut,
                s.MemoryExceeded,
                s.PassedTests,
                s.TotalTests,
                s.CompileMs,
                s.ExecutionMs,
                s.CreatedAt))
            .ToListAsync(ct);

        var pr = await _db.SimulatedPullRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ScenarioId == scenario.Id, ct);

        PullRequestResultSummaryDto? prSummary = null;
        if (pr is not null)
        {
            var comments = await _db.PullRequestComments
                .AsNoTracking()
                .Where(c => c.PullRequestId == pr.Id)
                .OrderBy(c => c.CreatedAt)
                .ToListAsync(ct);

            var commentDtos = comments.Select(c => new PullRequestCommentDto(
                c.Id,
                c.SubmissionId,
                c.ParentCommentId,
                c.AuthorRole,
                c.AuthorName,
                c.AuthorTitle,
                c.CommentKind,
                c.Verdict,
                c.Severity,
                c.FilePath,
                c.LineNumber,
                c.CodeSnippet,
                c.Body,
                c.IsResolved,
                c.CreatedAt.ToUniversalTime())).ToList();

            var learnerReplies = comments.Count(c =>
                string.Equals(c.AuthorRole, PullRequestConstants.AuthorRoles.Learner, StringComparison.OrdinalIgnoreCase));

            prSummary = new PullRequestResultSummaryDto(
                Id: pr.Id,
                PrNumber: pr.PrNumber,
                Title: pr.Title,
                Description: pr.Description,
                SourceBranch: pr.SourceBranch,
                TargetBranch: pr.TargetBranch,
                Status: pr.Status,
                PushCount: pr.PushCount,
                CreatedAt: pr.CreatedAt.ToUniversalTime(),
                MergedAt: pr.MergedAt?.ToUniversalTime(),
                ReviewerCommentCount: comments.Count - learnerReplies,
                LearnerReplyCount: learnerReplies,
                Comments: commentDtos);
        }

        var lastDraftAt = await _db.WorkspaceCodeDrafts
            .AsNoTracking()
            .Where(d => d.UserId == userId && d.ScenarioId == scenario.Id)
            .Select(d => (DateTimeOffset?)d.UpdatedAt)
            .OrderByDescending(x => x)
            .FirstOrDefaultAsync(ct);

        var lightSubs = submissions
            .Select(s => new SubmissionLightRow(
                s.ScenarioId,
                s.AttemptNumber,
                s.Status,
                s.Score,
                s.Rating,
                s.PassedTests,
                s.TotalTests,
                s.CreatedAt))
            .ToList();

        var prLight = pr is null
            ? null
            : new PullRequestLightRow(pr.ScenarioId, pr.PrNumber, pr.Status, pr.PushCount, pr.MergedAt, pr.UpdatedAt);

        var progressItem = BuildProgressItem(
            enrollment,
            scenario,
            lightSubs,
            prLight,
            lastDraftAt.HasValue,
            lastDraftAt,
            DateTimeOffset.UtcNow);

        Guid? selectedSubmissionId = null;
        if (submissions.Count > 0)
        {
            if (attemptId.HasValue && submissions.Any(s => s.Id == attemptId.Value))
            {
                selectedSubmissionId = attemptId.Value;
            }
            selectedSubmissionId ??= submissions[^1].Id;
        }

        TaskSubmissionEntity? selectedEntity = selectedSubmissionId.HasValue
            ? await _db.TaskSubmissions
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    s => s.Id == selectedSubmissionId.Value && s.UserId == userId && s.ScenarioId == scenario.Id,
                    ct)
            : null;

        var deltasById = new Dictionary<Guid, int?>(submissions.Count);
        int? previousScore = null;
        foreach (var row in submissions)
        {
            int? delta = previousScore.HasValue ? row.Score - previousScore.Value : null;
            previousScore = row.Score;
            deltasById[row.Id] = delta;
        }

        TaskSubmissionDetailDto? selectedDetail = selectedEntity is null
            ? null
            : MapSubmissionDetail(selectedEntity, scenario.Code, deltasById.GetValueOrDefault(selectedEntity.Id));

        var summaries = new List<TaskSubmissionSummaryDto>(submissions.Count);
        foreach (var row in submissions)
        {
            var isSelected = selectedDetail is not null && row.Id == selectedDetail.Id;

            summaries.Add(new TaskSubmissionSummaryDto(
                Id: row.Id,
                AttemptNumber: row.AttemptNumber,
                ParentSubmissionId: row.ParentSubmissionId,
                RevisionNote: row.RevisionNote,
                Status: row.Status,
                Score: row.Score,
                ScoreDelta: deltasById.GetValueOrDefault(row.Id),
                Rating: row.Rating,
                Compiled: row.Compiled,
                TimedOut: row.TimedOut,
                MemoryExceeded: row.MemoryExceeded,
                PassedTests: row.PassedTests,
                TotalTests: row.TotalTests,
                CompileMs: row.CompileMs,
                ExecutionMs: row.ExecutionMs,
                FileCount: isSelected ? selectedDetail!.CodeSnapshot.Count : 0,
                FeedbackSummary: isSelected ? selectedDetail!.Feedback.Summary : string.Empty,
                CreatedAt: row.CreatedAt.ToUniversalTime()));
        }

        summaries.Reverse(); // Newest attempt first

        var bestRow = submissions.OrderByDescending(s => s.Score).ThenByDescending(s => s.AttemptNumber).FirstOrDefault();
        int? firstScore = submissions.Count > 0 ? submissions[0].Score : null;
        int? finalScore = submissions.Count > 0 ? submissions[^1].Score : null;
        int? scoreImprovement = submissions.Count > 1 && firstScore.HasValue && finalScore.HasValue
            ? finalScore.Value - firstScore.Value
            : null;

        var (company, team) = ParseContexts(scenario);

        var dto = new CompletedSimulationResultDto(
            Simulation: progressItem,
            CompanyIndustry: company.Industry,
            CompanyLocation: company.Location,
            SprintGoal: team.SprintGoal,
            TotalAttempts: submissions.Count,
            BestScore: bestRow?.Score,
            FirstScore: firstScore,
            FinalScore: finalScore,
            ScoreImprovement: scoreImprovement,
            BestRating: bestRow?.Rating,
            SelectedSubmissionId: selectedDetail?.Id,
            Attempts: summaries,
            SelectedAttempt: selectedDetail,
            PullRequest: prSummary);

        return new CompletedResultLookup(CompletedResultLookupStatus.Found, dto, scenario.Code, scenario.Title);
    }

    public async Task<TaskSubmissionDetailDto?> GetCompletedAttemptDetailAsync(
        Guid userId,
        string scenarioCode,
        Guid submissionId,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scenarioCode))
        {
            return null;
        }

        var normalized = scenarioCode.Trim().ToUpperInvariant();
        var enrollment = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.Status == EnrollmentStatus.Completed
                     && e.Scenario != null
                     && e.Scenario.Code.ToUpper() == normalized,
                ct);

        if (enrollment?.Scenario is null)
        {
            return null;
        }

        var entity = await _db.TaskSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(
                s => s.Id == submissionId && s.UserId == userId && s.ScenarioId == enrollment.ScenarioId,
                ct);

        if (entity is null)
        {
            return null;
        }

        var previousScore = await _db.TaskSubmissions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.ScenarioId == enrollment.ScenarioId && s.AttemptNumber < entity.AttemptNumber)
            .OrderByDescending(s => s.AttemptNumber)
            .Select(s => (int?)s.Score)
            .FirstOrDefaultAsync(ct);

        int? delta = previousScore.HasValue ? entity.Score - previousScore.Value : null;
        return MapSubmissionDetail(entity, enrollment.Scenario.Code, delta);
    }

    private static LearnerSimulationProgressItemDto BuildProgressItem(
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        List<SubmissionLightRow>? subs,
        PullRequestLightRow? pr,
        bool hasDraft,
        DateTimeOffset? lastDraftAt,
        DateTimeOffset now)
    {
        var (company, team) = ParseContexts(scenario);
        var status = enrollment.Status.ToDbString();

        var effectiveElapsed = enrollment.ElapsedSeconds;
        if (enrollment.Status == EnrollmentStatus.Active)
        {
            var activeSince = enrollment.ResumedAt ?? enrollment.StartedAt;
            effectiveElapsed += (int)Math.Max(0, Math.Floor((now - activeSince).TotalSeconds));
        }

        var attemptCount = subs?.Count ?? 0;
        var latestSub = subs is { Count: > 0 } ? subs[^1] : null;
        int? bestScore = subs is { Count: > 0 } ? subs.Max(s => s.Score) : null;
        var hasPassedSub = subs is { Count: > 0 } &&
            subs.Any(s => string.Equals(s.Status, TaskSubmissionConstants.Statuses.Passed, StringComparison.Ordinal));

        var lastActivity = enrollment.UpdatedAt;
        if (lastDraftAt.HasValue && lastDraftAt.Value > lastActivity) lastActivity = lastDraftAt.Value;
        if (latestSub is not null && latestSub.CreatedAt > lastActivity) lastActivity = latestSub.CreatedAt;
        if (pr is not null && pr.UpdatedAt > lastActivity) lastActivity = pr.UpdatedAt;

        var (progressPct, stageLabel) = ComputeWorkflowProgress(
            enrollment.Status,
            hasDraft,
            latestSub,
            hasPassedSub,
            pr);

        return new LearnerSimulationProgressItemDto(
            EnrollmentId: enrollment.Id,
            ScenarioId: scenario.Id,
            ScenarioCode: scenario.Code,
            ScenarioTitle: scenario.Title,
            TicketId: string.IsNullOrWhiteSpace(team.TicketId) ? scenario.Code : team.TicketId,
            CompanyName: company.Name,
            SquadName: team.SquadName,
            RoleTrack: scenario.RoleTrack,
            DifficultyLevel: scenario.DifficultyLevel.ToDbString(),
            XpReward: scenario.XpReward,
            EstimatedMinutes: scenario.EstimatedMinutes,
            RequiredSkills: scenario.RequiredSkills ?? [],
            EnrollmentStatus: status,
            StartedAt: enrollment.StartedAt.ToUniversalTime(),
            PausedAt: enrollment.PausedAt?.ToUniversalTime(),
            CompletedAt: enrollment.CompletedAt?.ToUniversalTime(),
            LastActivityAt: lastActivity.ToUniversalTime(),
            ElapsedSeconds: Math.Max(0, effectiveElapsed),
            PauseCount: enrollment.PauseCount,
            HasSavedDraft: hasDraft,
            LastDraftSavedAt: lastDraftAt?.ToUniversalTime(),
            AttemptCount: attemptCount,
            BestScore: bestScore,
            LatestScore: latestSub?.Score,
            LatestRating: latestSub?.Rating,
            LatestSubmissionStatus: latestSub?.Status,
            LatestPassedTests: latestSub?.PassedTests ?? 0,
            LatestTotalTests: latestSub?.TotalTests ?? 0,
            LastSubmittedAt: latestSub?.CreatedAt.ToUniversalTime(),
            PullRequestStatus: pr?.Status,
            PullRequestNumber: pr?.PrNumber,
            PullRequestPushCount: pr?.PushCount ?? 0,
            PullRequestMergedAt: pr?.MergedAt?.ToUniversalTime(),
            ProgressPercent: progressPct,
            CurrentStageLabel: stageLabel);
    }

    private static (int Percent, string StageLabel) ComputeWorkflowProgress(
        EnrollmentStatus enrollmentStatus,
        bool hasDraft,
        SubmissionLightRow? latestSub,
        bool hasPassedSub,
        PullRequestLightRow? pr)
    {
        if (enrollmentStatus == EnrollmentStatus.Completed ||
            string.Equals(pr?.Status, PullRequestConstants.Statuses.Merged, StringComparison.Ordinal))
        {
            return (100, "Completed");
        }

        if (string.Equals(pr?.Status, PullRequestConstants.Statuses.Approved, StringComparison.Ordinal))
        {
            return (90, "PR approved — ready to merge");
        }

        if (string.Equals(pr?.Status, PullRequestConstants.Statuses.ChangesRequested, StringComparison.Ordinal))
        {
            return (75, "PR changes requested");
        }

        if (hasPassedSub)
        {
            return (80, "Tests passing — open PR");
        }

        if (latestSub is not null)
        {
            if (latestSub.TotalTests > 0 && latestSub.PassedTests > 0)
            {
                var pct = 35 + (int)Math.Round(35.0 * latestSub.PassedTests / latestSub.TotalTests, MidpointRounding.AwayFromZero);
                return (Math.Clamp(pct, 35, 70), "Debugging tests");
            }

            return latestSub.Status switch
            {
                TaskSubmissionConstants.Statuses.CompileError => (35, "Fixing build errors"),
                TaskSubmissionConstants.Statuses.RuntimeError => (35, "Debugging runtime error"),
                _ => (35, "Revising solution")
            };
        }

        if (hasDraft)
        {
            return (25, "Coding in progress");
        }

        return (10, "Reviewing brief");
    }

    private static TaskSubmissionDetailDto MapSubmissionDetail(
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
            return new SubmissionFeedbackLogDto(string.Empty, [], [], [], [], [], string.Empty, string.Empty);
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<SubmissionFeedbackLogDto>(json, JsonOptions);
            if (parsed is not null)
            {
                return parsed with
                {
                    Criteria = parsed.Criteria ?? [],
                    Tests = parsed.Tests ?? [],
                    Diagnostics = parsed.Diagnostics ?? [],
                    QualityChecks = parsed.QualityChecks ?? [],
                    Improvements = parsed.Improvements ?? [],
                    Stdout = parsed.Stdout ?? string.Empty,
                    Stderr = parsed.Stderr ?? string.Empty
                };
            }
        }
        catch
        {
            // Fall through to empty feedback object
        }

        return new SubmissionFeedbackLogDto(string.Empty, [], [], [], [], [], string.Empty, string.Empty);
    }

    private static (ScenarioCompanyContextDto Company, ScenarioTeamContextDto Team) ParseContexts(ScenarioEntity scenario)
    {
        using var compDoc = ParseDoc(scenario.CompanyContext);
        var cRoot = compDoc.RootElement;
        var company = new ScenarioCompanyContextDto(
            GetString(cRoot, "name"),
            GetString(cRoot, "location"),
            GetString(cRoot, "industry"),
            GetString(cRoot, "summary"));

        using var teamDoc = ParseDoc(scenario.TeamContext);
        var tRoot = teamDoc.RootElement;
        var team = new ScenarioTeamContextDto(
            GetString(tRoot, "squadName"),
            GetString(tRoot, "leadRole"),
            GetString(tRoot, "ticketId"),
            GetString(tRoot, "sprintGoal"));

        return (company, team);
    }

    private static string GetString(JsonElement el, string prop)
    {
        return el.ValueKind == JsonValueKind.Object &&
               el.TryGetProperty(prop, out var val) &&
               val.ValueKind == JsonValueKind.String
            ? val.GetString() ?? string.Empty
            : string.Empty;
    }

    private static JsonDocument ParseDoc(string json)
    {
        try
        {
            return JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
        }
        catch (JsonException)
        {
            return JsonDocument.Parse("{}");
        }
    }

    private sealed record SubmissionLightRow(
        Guid ScenarioId,
        int AttemptNumber,
        string Status,
        int Score,
        string Rating,
        int PassedTests,
        int TotalTests,
        DateTimeOffset CreatedAt);

    private sealed record SubmissionSummaryRow(
        Guid Id,
        Guid ScenarioId,
        int AttemptNumber,
        Guid? ParentSubmissionId,
        string? RevisionNote,
        string Status,
        int Score,
        string Rating,
        bool Compiled,
        bool TimedOut,
        bool MemoryExceeded,
        int PassedTests,
        int TotalTests,
        long CompileMs,
        long ExecutionMs,
        DateTimeOffset CreatedAt);

    private sealed record PullRequestLightRow(
        Guid ScenarioId,
        int PrNumber,
        string Status,
        int PushCount,
        DateTimeOffset? MergedAt,
        DateTimeOffset UpdatedAt);
}
