using System.Text.Json;
using System.Text.RegularExpressions;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;

namespace devex.Services;

public sealed class PullRequestNotFoundException(string message) : Exception(message);
public sealed class PullRequestValidationException(string message) : Exception(message);
public sealed class PullRequestConflictException(string message) : Exception(message);

public sealed class PullRequestService
{
    private const int MinTitleLength = 3;
    private const int MaxTitleLength = 120;
    private const int MaxDescriptionLength = 2000;
    private const int MinCommentLength = 2;
    private const int MaxCommentLength = 1000;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly AppDbContext _db;
    private readonly IScenarioService _scenarioService;
    private readonly ITestRunnerService _testRunnerService;
    private readonly TaskSubmissionService _submissionService;
    private readonly TeamFeedService _teamFeed;
    private readonly SimulationTaskService _taskService;

    public PullRequestService(
        AppDbContext db,
        IScenarioService scenarioService,
        ITestRunnerService testRunnerService,
        TaskSubmissionService submissionService,
        TeamFeedService teamFeed,
        SimulationTaskService taskService)
    {
        _db = db;
        _scenarioService = scenarioService;
        _testRunnerService = testRunnerService;
        _submissionService = submissionService;
        _teamFeed = teamFeed;
        _taskService = taskService;
    }

    public async Task<string?> GetPullRequestStatusAsync(Guid userId, Guid scenarioId, CancellationToken ct = default)
    {
        return await _db.SimulatedPullRequests
            .AsNoTracking()
            .Where(p => p.UserId == userId && p.ScenarioId == scenarioId)
            .Select(p => p.Status)
            .FirstOrDefaultAsync(ct);
    }

    public async Task<PullRequestWorkspaceStateResponse?> GetStateAsync(
        Guid userId,
        string scenarioIdOrCode,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            return null;
        }

        var (defaultBranch, defaultTitle) = BuildDefaults(scenario);
        var pr = await _db.SimulatedPullRequests
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ScenarioId == scenario.Id, ct);

        if (pr is null)
        {
            return new PullRequestWorkspaceStateResponse(false, defaultBranch, defaultTitle, null);
        }

        var detail = await BuildDetailAsync(pr, scenario, ct);
        return new PullRequestWorkspaceStateResponse(true, defaultBranch, defaultTitle, detail);
    }

    public async Task<PullRequestMutationResponse> OpenOrPushAsync(
        Guid userId,
        string authorDisplayName,
        string scenarioIdOrCode,
        OpenOrUpdatePullRequestRequest? request,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            throw new PullRequestNotFoundException("Scenario not found.");
        }

        if (request?.Files is null || request.Files.Count == 0)
        {
            throw new PullRequestValidationException("At least one C# file is required to open or update a pull request.");
        }

        var enrollment = await _db.SimulationEnrollments
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.ScenarioId == scenario.Id
                     && e.Status != EnrollmentStatus.Dropped,
                ct);

        if (enrollment is not null && enrollment.Status == EnrollmentStatus.Completed)
        {
            throw new PullRequestConflictException("This scenario is completed and archived in read-only mode.");
        }

        var resumeUpdate = await _teamFeed.ResumeIfPausedAsync(enrollment, ct);

        var existingPr = await _db.SimulatedPullRequests
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ScenarioId == scenario.Id, ct);

        if (existingPr is not null && existingPr.Status == PullRequestConstants.Statuses.Merged)
        {
            throw new PullRequestConflictException("This pull request has already been merged and cannot be updated.");
        }

        var (defaultBranch, defaultTitle) = BuildDefaults(scenario);
        string title;
        string? description;

        if (existingPr is null)
        {
            title = string.IsNullOrWhiteSpace(request.Title) ? defaultTitle : request.Title.Trim();
            if (title.Length < MinTitleLength || title.Length > MaxTitleLength)
            {
                throw new PullRequestValidationException($"PR title must be between {MinTitleLength} and {MaxTitleLength} characters.");
            }

            description = NormalizeDescription(request.Description);
        }
        else
        {
            title = string.IsNullOrWhiteSpace(request.Title) ? existingPr.Title : request.Title.Trim();
            if (title.Length < MinTitleLength || title.Length > MaxTitleLength)
            {
                throw new PullRequestValidationException($"PR title must be between {MinTitleLength} and {MaxTitleLength} characters.");
            }

            description = request.Description is null ? existingPr.Description : NormalizeDescription(request.Description);
        }

        var starterFiles = _testRunnerService.LoadStarterFiles(scenario);
        if (existingPr is not null)
        {
            var headSnapshotJson = await _db.TaskSubmissions
                .AsNoTracking()
                .Where(s => s.Id == existingPr.HeadSubmissionId)
                .Select(s => s.CodeSnapshotJson)
                .FirstOrDefaultAsync(ct);

            if (headSnapshotJson is not null && SnapshotsMatch(headSnapshotJson, starterFiles, request.Files))
            {
                throw new PullRequestConflictException("No new code changes detected. Edit your code before pushing to this pull request.");
            }
        }

        var (headSubmission, submissionHistory) = await ResolveHeadSubmissionAsync(
            userId,
            scenario,
            starterFiles,
            request,
            existingPr?.HeadSubmissionId,
            ct);

        var snapshot = DeserializeCodeSnapshot(headSubmission.CodeSnapshotJson);
        var feedback = DeserializeFeedback(headSubmission.FeedbackJson);

        var scenarioEntity = await _db.Scenarios.AsNoTracking().FirstAsync(s => s.Id == scenario.Id, ct);
        var profile = TeamEventScriptCatalog.ResolveProfile(scenarioEntity, scenario.TeamContext, scenario.CompanyContext);
        var review = EvaluateCodeReview(scenario.Code, headSubmission, feedback, snapshot);

        var now = DateTimeOffset.UtcNow;
        var isNewPr = existingPr is null;
        if (existingPr is null)
        {
            var enrollmentId = await _db.SimulationEnrollments
                .AsNoTracking()
                .Where(e => e.UserId == userId && e.ScenarioId == scenario.Id && e.Status != EnrollmentStatus.Dropped)
                .Select(e => (Guid?)e.Id)
                .FirstOrDefaultAsync(ct);

            existingPr = new SimulatedPullRequestEntity
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ScenarioId = scenario.Id,
                EnrollmentId = enrollmentId,
                HeadSubmissionId = headSubmission.Id,
                PrNumber = 1,
                SourceBranch = defaultBranch,
                TargetBranch = "main",
                Title = title,
                Description = description,
                Status = review.Approved ? PullRequestConstants.Statuses.Approved : PullRequestConstants.Statuses.ChangesRequested,
                PushCount = 1,
                CreatedAt = now,
                UpdatedAt = now
            };

            _db.SimulatedPullRequests.Add(existingPr);
        }
        else
        {
            // Resolve prior inline comments before adding findings for the new push.
            var priorInline = await _db.PullRequestComments
                .Where(c => c.PullRequestId == existingPr.Id
                            && c.CommentKind == PullRequestConstants.CommentKinds.Inline
                            && !c.IsResolved)
                .ToListAsync(ct);
            foreach (var c in priorInline)
            {
                c.IsResolved = true;
            }

            existingPr.HeadSubmissionId = headSubmission.Id;
            existingPr.Title = title;
            existingPr.Description = description;
            existingPr.PushCount += 1;
            existingPr.Status = review.Approved ? PullRequestConstants.Statuses.Approved : PullRequestConstants.Statuses.ChangesRequested;
            existingPr.UpdatedAt = now;
        }

        await _db.SaveChangesAsync(ct);

        var newComments = new List<PullRequestCommentEntity>();
        var commentTime = now;

        if (!headSubmission.Compiled || headSubmission.TimedOut || headSubmission.MemoryExceeded || headSubmission.PassedTests < headSubmission.TotalTests)
        {
            var ciBody = !headSubmission.Compiled
                ? $"CI Check failed: build did not compile for attempt #{headSubmission.AttemptNumber}."
                : headSubmission.TimedOut
                    ? $"CI Check failed: execution timed out on attempt #{headSubmission.AttemptNumber}."
                    : headSubmission.MemoryExceeded
                        ? $"CI Check failed: execution exceeded memory limit on attempt #{headSubmission.AttemptNumber}."
                        : $"CI Check failed: {headSubmission.PassedTests}/{headSubmission.TotalTests} unit tests passing on attempt #{headSubmission.AttemptNumber}.";

            newComments.Add(new PullRequestCommentEntity
            {
                Id = Guid.NewGuid(),
                PullRequestId = existingPr.Id,
                SubmissionId = headSubmission.Id,
                AuthorRole = PullRequestConstants.AuthorRoles.QaTester,
                AuthorName = profile.QaTester.Name,
                AuthorTitle = profile.QaTester.Title,
                CommentKind = PullRequestConstants.CommentKinds.ReviewSummary,
                Verdict = PullRequestConstants.Verdicts.Commented,
                Severity = PullRequestConstants.Severities.Blocking,
                Body = ciBody,
                CreatedAt = commentTime
            });
            commentTime = commentTime.AddMilliseconds(10);
        }

        newComments.Add(new PullRequestCommentEntity
        {
            Id = Guid.NewGuid(),
            PullRequestId = existingPr.Id,
            SubmissionId = headSubmission.Id,
            AuthorRole = PullRequestConstants.AuthorRoles.TechLead,
            AuthorName = profile.TechLead.Name,
            AuthorTitle = profile.TechLead.Title,
            CommentKind = PullRequestConstants.CommentKinds.ReviewSummary,
            Verdict = review.Approved ? PullRequestConstants.Verdicts.Approved : PullRequestConstants.Verdicts.ChangesRequested,
            Severity = review.Approved ? PullRequestConstants.Severities.Praise : PullRequestConstants.Severities.Blocking,
            Body = review.SummaryBody,
            CreatedAt = commentTime
        });

        foreach (var finding in review.Findings)
        {
            commentTime = commentTime.AddMilliseconds(10);
            newComments.Add(new PullRequestCommentEntity
            {
                Id = Guid.NewGuid(),
                PullRequestId = existingPr.Id,
                SubmissionId = headSubmission.Id,
                AuthorRole = PullRequestConstants.AuthorRoles.TechLead,
                AuthorName = profile.TechLead.Name,
                AuthorTitle = profile.TechLead.Title,
                CommentKind = PullRequestConstants.CommentKinds.Inline,
                Verdict = PullRequestConstants.Verdicts.Commented,
                Severity = finding.Severity,
                FilePath = finding.FilePath,
                LineNumber = finding.LineNumber,
                CodeSnippet = finding.CodeSnippet,
                Body = finding.Body,
                IsResolved = false,
                CreatedAt = commentTime
            });
        }

        _db.PullRequestComments.AddRange(newComments);
        await _db.SaveChangesAsync(ct);

        if (enrollment is not null)
        {
            await _taskService.AutoTransitionOnPullRequestReviewAsync(
                userId,
                enrollment,
                scenarioEntity,
                existingPr.PrNumber,
                existingPr.PushCount,
                review.Approved,
                isNewPr,
                profile.TechLead.Name,
                ct);
        }

        var teamUpdate = await _teamFeed.TryTriggerPullRequestReviewAsync(
            userId,
            scenarioEntity,
            existingPr.Id,
            existingPr.PrNumber,
            existingPr.PushCount,
            review.Approved,
            headSubmission.PassedTests,
            headSubmission.TotalTests,
            isNewPr,
            ct);

        teamUpdate ??= resumeUpdate;

        submissionHistory ??= await _submissionService.GetHistoryAsync(userId, scenario.Code, ct);
        var detail = await BuildDetailAsync(existingPr, scenario, ct);
        return new PullRequestMutationResponse(detail, submissionHistory, teamUpdate);
    }

    public async Task<PullRequestMutationResponse> AddCommentAsync(
        Guid userId,
        string authorDisplayName,
        string scenarioIdOrCode,
        AddPullRequestCommentRequest? request,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            throw new PullRequestNotFoundException("Scenario not found.");
        }

        var pr = await _db.SimulatedPullRequests
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ScenarioId == scenario.Id, ct);
        if (pr is null)
        {
            throw new PullRequestNotFoundException("Open a pull request before posting comments.");
        }

        var enrollment = await _db.SimulationEnrollments
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.ScenarioId == scenario.Id
                     && e.Status != EnrollmentStatus.Dropped,
                ct);

        if (enrollment is not null && enrollment.Status == EnrollmentStatus.Completed)
        {
            throw new PullRequestConflictException("This scenario is completed and archived in read-only mode.");
        }

        await _teamFeed.ResumeIfPausedAsync(enrollment, ct);

        var body = request?.Body?.Trim() ?? string.Empty;
        if (body.Length < MinCommentLength || body.Length > MaxCommentLength)
        {
            throw new PullRequestValidationException($"Comment must be between {MinCommentLength} and {MaxCommentLength} characters.");
        }

        Guid? parentId = null;
        if (request?.ParentCommentId.HasValue == true)
        {
            var exists = await _db.PullRequestComments
                .AsNoTracking()
                .AnyAsync(c => c.Id == request.ParentCommentId.Value && c.PullRequestId == pr.Id, ct);
            if (!exists)
            {
                throw new PullRequestValidationException("The comment you are replying to does not belong to this pull request.");
            }
            parentId = request.ParentCommentId.Value;
        }

        var now = DateTimeOffset.UtcNow;
        var learnerComment = new PullRequestCommentEntity
        {
            Id = Guid.NewGuid(),
            PullRequestId = pr.Id,
            SubmissionId = pr.HeadSubmissionId,
            ParentCommentId = parentId,
            AuthorRole = PullRequestConstants.AuthorRoles.Learner,
            AuthorName = string.IsNullOrWhiteSpace(authorDisplayName) ? "Junior Developer" : authorDisplayName.Trim(),
            AuthorTitle = "Junior C# Developer",
            CommentKind = PullRequestConstants.CommentKinds.Reply,
            Body = body,
            CreatedAt = now
        };
        _db.PullRequestComments.Add(learnerComment);

        if (pr.Status != PullRequestConstants.Statuses.Merged)
        {
            var scenarioEntity = await _db.Scenarios.AsNoTracking().FirstAsync(s => s.Id == scenario.Id, ct);
            var profile = TeamEventScriptCatalog.ResolveProfile(scenarioEntity, scenario.TeamContext, scenario.CompanyContext);
            TeamPersonaDto responder;
            string replyText;
            if (pr.Status == PullRequestConstants.Statuses.Approved)
            {
                responder = profile.TechLead;
                replyText = "Thanks! Everything looks good on my end—go ahead and click Merge Pull Request when you're ready.";
            }
            else
            {
                var (matchedResponder, matchedReply) = TeamEventScriptCatalog.MatchBlockedReplyWithSpeaker(profile, body, null, 0);
                responder = matchedResponder;
                replyText = matchedReply ?? "Got it—push your updated code when ready and I'll re-run the review.";
            }

            _db.PullRequestComments.Add(new PullRequestCommentEntity
            {
                Id = Guid.NewGuid(),
                PullRequestId = pr.Id,
                SubmissionId = pr.HeadSubmissionId,
                ParentCommentId = parentId ?? learnerComment.Id,
                AuthorRole = responder.Role,
                AuthorName = responder.Name,
                AuthorTitle = responder.Title,
                CommentKind = PullRequestConstants.CommentKinds.Reply,
                Verdict = PullRequestConstants.Verdicts.Commented,
                Body = replyText,
                CreatedAt = now.AddMilliseconds(50)
            });
        }

        pr.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var detail = await BuildDetailAsync(pr, scenario, ct);
        return new PullRequestMutationResponse(detail, null, null);
    }

    public async Task<PullRequestMutationResponse> MergeAsync(
        Guid userId,
        string scenarioIdOrCode,
        CancellationToken ct = default)
    {
        var scenario = await _scenarioService.GetPublishedScenarioAsync(scenarioIdOrCode, userId, ct);
        if (scenario is null)
        {
            throw new PullRequestNotFoundException("Scenario not found.");
        }

        var pr = await _db.SimulatedPullRequests
            .FirstOrDefaultAsync(p => p.UserId == userId && p.ScenarioId == scenario.Id, ct);
        if (pr is null)
        {
            throw new PullRequestNotFoundException("No pull request found for this scenario.");
        }

        if (pr.Status == PullRequestConstants.Statuses.Merged)
        {
            throw new PullRequestConflictException("This pull request has already been merged.");
        }

        if (pr.Status != PullRequestConstants.Statuses.Approved)
        {
            throw new PullRequestConflictException("Cannot merge while changes are requested. Fix the flagged issues and push your latest code first.");
        }

        var headSubmission = await _db.TaskSubmissions
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == pr.HeadSubmissionId, ct);

        if (headSubmission is null
            || !headSubmission.Compiled
            || headSubmission.TimedOut
            || headSubmission.MemoryExceeded
            || headSubmission.TotalTests <= 0
            || headSubmission.PassedTests != headSubmission.TotalTests)
        {
            throw new PullRequestConflictException("Cannot merge until the latest pull request submission compiles and passes all unit tests.");
        }

        var now = DateTimeOffset.UtcNow;
        pr.Status = PullRequestConstants.Statuses.Merged;
        pr.MergedAt = now;
        pr.UpdatedAt = now;

        var enrollment = await _db.SimulationEnrollments
            .FirstOrDefaultAsync(e => e.UserId == userId && e.ScenarioId == scenario.Id, ct);

        if (enrollment is null)
        {
            enrollment = new SimulationEnrollmentEntity
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                ScenarioId = scenario.Id,
                Status = EnrollmentStatus.Completed,
                StartedAt = now,
                CompletedAt = now,
                ElapsedSeconds = 0,
                PauseCount = 0,
                CreatedAt = now,
                UpdatedAt = now
            };
            _db.SimulationEnrollments.Add(enrollment);
        }
        else if (enrollment.Status != EnrollmentStatus.Completed)
        {
            if (enrollment.Status == EnrollmentStatus.Active)
            {
                var activeSince = enrollment.ResumedAt ?? enrollment.StartedAt;
                enrollment.ElapsedSeconds += (int)Math.Max(0, Math.Floor((now - activeSince).TotalSeconds));
            }
            enrollment.Status = EnrollmentStatus.Completed;
            enrollment.CompletedAt = now;
            enrollment.PausedAt = null;
            enrollment.DroppedAt = null;
            enrollment.UpdatedAt = now;
        }

        pr.EnrollmentId = enrollment.Id;

        var scenarioEntity = await _db.Scenarios.AsNoTracking().FirstAsync(s => s.Id == scenario.Id, ct);
        var profile = TeamEventScriptCatalog.ResolveProfile(scenarioEntity, scenario.TeamContext, scenario.CompanyContext);
        _db.PullRequestComments.Add(new PullRequestCommentEntity
        {
            Id = Guid.NewGuid(),
            PullRequestId = pr.Id,
            SubmissionId = pr.HeadSubmissionId,
            AuthorRole = PullRequestConstants.AuthorRoles.ProjectManager,
            AuthorName = profile.ProjectManager.Name,
            AuthorTitle = profile.ProjectManager.Title,
            CommentKind = PullRequestConstants.CommentKinds.ReviewSummary,
            Verdict = PullRequestConstants.Verdicts.Approved,
            Severity = PullRequestConstants.Severities.Praise,
            Body = $"PR #{pr.PrNumber} merged into `{pr.TargetBranch}`. {scenario.TeamContext.TicketId} is complete — +{scenario.XpReward} XP awarded!",
            CreatedAt = now
        });

        await _db.SaveChangesAsync(ct);

        await _taskService.MarkAllDoneForEnrollmentAsync(
            userId,
            enrollment,
            scenarioEntity,
            "Completed on pull request merge",
            changeSource: TaskChangeSource.AutoPr,
            actorName: profile.ProjectManager.Name,
            actorRole: PullRequestConstants.AuthorRoles.ProjectManager,
            ct: ct);

        var teamUpdate = await _teamFeed.TryTriggerPullRequestMergedAsync(
            userId,
            scenarioEntity,
            pr.Id,
            pr.PrNumber,
            pr.TargetBranch,
            ct);

        var detail = await BuildDetailAsync(pr, scenario, ct);
        return new PullRequestMutationResponse(detail, null, teamUpdate);
    }

    private async Task<(TaskSubmissionEntity Submission, TaskSubmissionHistoryResponse? History)> ResolveHeadSubmissionAsync(
        Guid userId,
        ScenarioDetailDto scenario,
        IReadOnlyList<WorkspaceFileDto> starterFiles,
        OpenOrUpdatePullRequestRequest request,
        Guid? parentSubmissionId,
        CancellationToken ct)
    {
        var latest = await _db.TaskSubmissions
            .AsNoTracking()
            .Where(s => s.UserId == userId && s.ScenarioId == scenario.Id)
            .OrderByDescending(s => s.AttemptNumber)
            .FirstOrDefaultAsync(ct);

        if (latest is not null && SnapshotsMatch(latest.CodeSnapshotJson, starterFiles, request.Files!))
        {
            return (latest, null);
        }

        var submitResult = await _submissionService.SubmitAsync(
            userId,
            scenario.Code,
            new SubmitTaskRequest(request.Files, request.RevisionNote, parentSubmissionId),
            ct,
            skipTaskAutoTransition: true);

        var created = await _db.TaskSubmissions
            .AsNoTracking()
            .FirstAsync(s => s.Id == submitResult.Submission.Id, ct);

        return (created, submitResult.History);
    }

    private async Task<PullRequestDetailDto> BuildDetailAsync(
        SimulatedPullRequestEntity pr,
        ScenarioDetailDto scenario,
        CancellationToken ct)
    {
        var head = await _db.TaskSubmissions
            .AsNoTracking()
            .FirstAsync(s => s.Id == pr.HeadSubmissionId, ct);

        var comments = await _db.PullRequestComments
            .AsNoTracking()
            .Where(c => c.PullRequestId == pr.Id)
            .OrderBy(c => c.CreatedAt)
            .ToListAsync(ct);

        var starterFiles = _testRunnerService.LoadStarterFiles(scenario)
            .Where(f => !f.IsReadOnly)
            .ToList();
        var snapshot = DeserializeCodeSnapshot(head.CodeSnapshotJson);
        var diffs = BuildFileDiffs(starterFiles, snapshot);

        var blockingCount = comments.Count(c =>
            c.CommentKind == PullRequestConstants.CommentKinds.Inline
            && !c.IsResolved
            && c.Severity == PullRequestConstants.Severities.Blocking);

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

        return new PullRequestDetailDto(
            Id: pr.Id,
            ScenarioId: pr.ScenarioId,
            ScenarioCode: scenario.Code,
            PrNumber: pr.PrNumber,
            SourceBranch: pr.SourceBranch,
            TargetBranch: pr.TargetBranch,
            Title: pr.Title,
            Description: pr.Description,
            Status: pr.Status,
            PushCount: pr.PushCount,
            HeadSubmissionId: head.Id,
            HeadAttemptNumber: head.AttemptNumber,
            HeadCompiled: head.Compiled,
            HeadTimedOut: head.TimedOut,
            HeadMemoryExceeded: head.MemoryExceeded,
            HeadPassedTests: head.PassedTests,
            HeadTotalTests: head.TotalTests,
            HeadScore: head.Score,
            XpReward: scenario.XpReward,
            CanPush: pr.Status != PullRequestConstants.Statuses.Merged,
            CanMerge: pr.Status == PullRequestConstants.Statuses.Approved,
            BlockingCommentCount: blockingCount,
            MergedAt: pr.MergedAt?.ToUniversalTime(),
            CreatedAt: pr.CreatedAt.ToUniversalTime(),
            UpdatedAt: pr.UpdatedAt.ToUniversalTime(),
            FilesChanged: diffs,
            Comments: commentDtos);
    }

    private static (string SourceBranch, string DefaultTitle) BuildDefaults(ScenarioDetailDto scenario)
    {
        var ticket = string.IsNullOrWhiteSpace(scenario.TeamContext.TicketId)
            ? scenario.Code
            : scenario.TeamContext.TicketId.Trim();
        var branchTicket = Regex.Replace(ticket.ToLowerInvariant(), @"[^a-z0-9\-]", "-");
        return ($"fix/{branchTicket}", $"fix({ticket}): {scenario.Title}");
    }

    private static string? NormalizeDescription(string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }

        var trimmed = raw.Trim();
        if (trimmed.Length > MaxDescriptionLength)
        {
            throw new PullRequestValidationException($"PR description cannot exceed {MaxDescriptionLength} characters.");
        }

        return trimmed;
    }

    private static bool SnapshotsMatch(
        string snapshotJson,
        IReadOnlyList<WorkspaceFileDto> starterFiles,
        IReadOnlyList<CodeFileInput> submittedFiles)
    {
        var editablePaths = starterFiles
            .Where(f => !f.IsReadOnly)
            .Select(f => f.VirtualPath)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var latestMap = DeserializeCodeSnapshot(snapshotJson)
            .ToDictionary(f => f.Path, f => f.Content, StringComparer.OrdinalIgnoreCase);

        var incomingMap = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in submittedFiles)
        {
            if (string.IsNullOrWhiteSpace(file.Path))
            {
                continue;
            }
            var normalized = file.Path.Replace('\\', '/').Trim().TrimStart('/');
            if (editablePaths.Contains(normalized))
            {
                incomingMap[normalized] = file.Content ?? string.Empty;
            }
        }

        if (latestMap.Count != incomingMap.Count)
        {
            return false;
        }

        foreach (var kv in latestMap)
        {
            if (!incomingMap.TryGetValue(kv.Key, out var incoming) || !string.Equals(kv.Value, incoming, StringComparison.Ordinal))
            {
                return false;
            }
        }

        return true;
    }

    private sealed record ReviewFinding(string Severity, string FilePath, int? LineNumber, string? CodeSnippet, string Body);
    private sealed record ReviewResult(bool Approved, string SummaryBody, IReadOnlyList<ReviewFinding> Findings);

    private static ReviewResult EvaluateCodeReview(
        string scenarioCode,
        TaskSubmissionEntity submission,
        SubmissionFeedbackLogDto feedback,
        IReadOnlyList<SubmissionCodeFileDto> files)
    {
        var findings = new List<ReviewFinding>();

        if (!submission.Compiled)
        {
            foreach (var diag in feedback.Diagnostics.Where(d => !string.Equals(d.Severity, "warning", StringComparison.OrdinalIgnoreCase)).Take(4))
            {
                findings.Add(new ReviewFinding(
                    PullRequestConstants.Severities.Blocking,
                    diag.File,
                    diag.Line > 0 ? diag.Line : null,
                    null,
                    $"Compiler error {diag.Code}: {diag.Message}"));
            }
        }

        var normalizedCode = scenarioCode.Trim().ToUpperInvariant();
        foreach (var file in files)
        {
            var lines = SplitLines(file.Content);
            var inHttpPostAction = false;
            for (var i = 0; i < lines.Length; i++)
            {
                var line = lines[i];
                var trimmed = line.Trim();
                var lower = trimmed.ToLowerInvariant();
                var lineNo = i + 1;

                if (trimmed.StartsWith("[HttpPost", StringComparison.Ordinal))
                {
                    inHttpPostAction = true;
                }
                else if (trimmed.StartsWith("[HttpGet", StringComparison.Ordinal)
                         || trimmed.StartsWith("[HttpPut", StringComparison.Ordinal)
                         || trimmed.StartsWith("[HttpDelete", StringComparison.Ordinal)
                         || trimmed.StartsWith("[HttpPatch", StringComparison.Ordinal)
                         || trimmed.Contains("IActionResult Confirmation(", StringComparison.Ordinal))
                {
                    inHttpPostAction = false;
                }

                if (trimmed.StartsWith("catch", StringComparison.Ordinal) &&
                    trimmed.Contains('{') &&
                    trimmed.EndsWith('}') &&
                    string.IsNullOrWhiteSpace(trimmed[(trimmed.IndexOf('{') + 1)..^1]))
                {
                    findings.Add(new ReviewFinding(
                        PullRequestConstants.Severities.Blocking,
                        file.Path,
                        lineNo,
                        trimmed,
                        "Avoid empty `catch` blocks—handle or surface the error so failures are never swallowed."));
                }

                if (line.Contains(".Result", StringComparison.Ordinal) || line.Contains(".Wait()", StringComparison.Ordinal))
                {
                    findings.Add(new ReviewFinding(
                        PullRequestConstants.Severities.Blocking,
                        file.Path,
                        lineNo,
                        trimmed,
                        "Avoid blocking on tasks with `.Result` or `.Wait()`. Use `await` instead."));
                }

                if (trimmed.Contains("Console.WriteLine", StringComparison.Ordinal))
                {
                    findings.Add(new ReviewFinding(
                        PullRequestConstants.Severities.Suggestion,
                        file.Path,
                        lineNo,
                        trimmed,
                        "Remove leftover debug `Console.WriteLine` output before merging."));
                }

                if (lower.Contains("// bug") || lower.Contains("// defect hunt") ||
                    lower.Contains("// todo") || lower.Contains("// fixme") || lower.Contains("// hack"))
                {
                    findings.Add(new ReviewFinding(
                        PullRequestConstants.Severities.Suggestion,
                        file.Path,
                        lineNo,
                        trimmed,
                        "Clean up resolved `Bug` / `DEFECT HUNT` / `TODO` comment before merging."));
                }

                if (normalizedCode == "SCEN-CS-001")
                {
                    if (line.Contains("double ", StringComparison.Ordinal) || line.Contains("float ", StringComparison.Ordinal))
                    {
                        findings.Add(new ReviewFinding(
                            PullRequestConstants.Severities.Blocking,
                            file.Path,
                            lineNo,
                            trimmed,
                            "Use `decimal` instead of `double`/`float` for payroll calculations to avoid binary rounding errors."));
                    }

                    if (line.Contains("Math.Round(", StringComparison.Ordinal))
                    {
                        var statementWindow = string.Join(' ', lines.Skip(i).Take(6));
                        var closeParen = statementWindow.IndexOf(')', statementWindow.IndexOf("Math.Round(", StringComparison.Ordinal));
                        var roundCall = closeParen >= 0 ? statementWindow[..(closeParen + 1)] : statementWindow;
                        if (!roundCall.Contains("MidpointRounding.AwayFromZero", StringComparison.Ordinal))
                        {
                            findings.Add(new ReviewFinding(
                                PullRequestConstants.Severities.Blocking,
                                file.Path,
                                lineNo,
                                trimmed,
                                "Pass `MidpointRounding.AwayFromZero` to `Math.Round` so half-centavos round up consistently."));
                        }
                    }
                }
                else if (normalizedCode == "SCEN-CS-002" && submission.PassedTests < submission.TotalTests)
                {
                    if (line.Contains("int.Parse(", StringComparison.Ordinal) || line.Contains("Enum.Parse<", StringComparison.Ordinal))
                    {
                        findings.Add(new ReviewFinding(
                            PullRequestConstants.Severities.Blocking,
                            file.Path,
                            lineNo,
                            trimmed,
                            "Use `TryParse` instead of throwing `Parse` so malformed scanner lines are recorded in `parsingErrors`."));
                    }
                }
                else if (normalizedCode == "SCEN-CS-003")
                {
                    if (line.Contains("AddSingleton<DiscountCacheService>", StringComparison.Ordinal))
                    {
                        findings.Add(new ReviewFinding(
                            PullRequestConstants.Severities.Blocking,
                            file.Path,
                            lineNo,
                            trimmed,
                            "Captive dependency: register `DiscountCacheService` as `Scoped` (or use `IServiceScopeFactory`) instead of `Singleton` with a scoped `PromoDbContext`."));
                    }

                    if (inHttpPostAction && line.Contains("return View(\"Confirmation\"", StringComparison.Ordinal))
                    {
                        findings.Add(new ReviewFinding(
                            PullRequestConstants.Severities.Blocking,
                            file.Path,
                            lineNo,
                            trimmed,
                            "Use `RedirectToAction(\"Confirmation\", ...)` after POST to enforce the Post-Redirect-Get pattern."));
                    }
                }
                else if (normalizedCode == "SCEN-CS-004")
                {
                    if (line.Contains("_store.", StringComparison.Ordinal) &&
                        line.Contains("Async(", StringComparison.Ordinal) &&
                        !line.Contains("cancellationToken", StringComparison.Ordinal))
                    {
                        findings.Add(new ReviewFinding(
                            PullRequestConstants.Severities.Suggestion,
                            file.Path,
                            lineNo,
                            trimmed,
                            "Pass `cancellationToken` into async store calls so cancelled requests stop cleanly."));
                    }
                }
            }
        }

        var testsPass = submission.Compiled
                        && !submission.TimedOut
                        && !submission.MemoryExceeded
                        && submission.TotalTests > 0
                        && submission.PassedTests == submission.TotalTests;

        var blockingCount = findings.Count(f => f.Severity == PullRequestConstants.Severities.Blocking);
        var suggestionCount = findings.Count(f => f.Severity == PullRequestConstants.Severities.Suggestion);

        // Cap inline comments so the review stays scannable.
        var cappedFindings = findings
            .OrderBy(f => f.Severity == PullRequestConstants.Severities.Blocking ? 0 : 1)
            .ThenBy(f => f.FilePath, StringComparer.OrdinalIgnoreCase)
            .ThenBy(f => f.LineNumber ?? 0)
            .Take(10)
            .ToList();

        var approved = testsPass && blockingCount == 0;
        string summary;
        if (approved)
        {
            summary = suggestionCount == 0
                ? $"Looks good to me! All {submission.PassedTests}/{submission.TotalTests} unit tests are green with zero blocking issues. Ready to merge."
                : $"Approved! All {submission.PassedTests}/{submission.TotalTests} unit tests pass and there are no blockers. Left {suggestionCount} optional cleanup note{(suggestionCount == 1 ? "" : "s")}.";
        }
        else if (!submission.Compiled)
        {
            summary = "Requesting changes: the branch does not compile yet. Fix the build errors below and push your latest code.";
        }
        else if (!testsPass)
        {
            summary = $"Requesting changes: {submission.PassedTests}/{submission.TotalTests} unit tests passing"
                      + (blockingCount > 0 ? $" with {blockingCount} blocking review note{(blockingCount == 1 ? "" : "s")}." : ".")
                      + " Address the failures and push again for re-review.";
        }
        else
        {
            summary = $"Tests are green, but requesting changes for {blockingCount} blocking code review issue{(blockingCount == 1 ? "" : "s")} below.";
        }

        return new ReviewResult(approved, summary, cappedFindings);
    }

    private static IReadOnlyList<PullRequestFileDiffDto> BuildFileDiffs(
        IReadOnlyList<WorkspaceFileDto> starterFiles,
        IReadOnlyList<SubmissionCodeFileDto> submittedFiles)
    {
        var submittedMap = submittedFiles.ToDictionary(f => f.Path, f => f.Content, StringComparer.OrdinalIgnoreCase);
        var diffs = new List<PullRequestFileDiffDto>();

        foreach (var starter in starterFiles)
        {
            var newContent = submittedMap.TryGetValue(starter.VirtualPath, out var content)
                ? content
                : starter.Content;

            var oldLines = SplitLines(starter.Content);
            var newLines = SplitLines(newContent);
            var diffLines = ComputeLineDiff(oldLines, newLines);
            var added = diffLines.Count(l => l.Type == "add");
            var removed = diffLines.Count(l => l.Type == "del");

            diffs.Add(new PullRequestFileDiffDto(
                starter.VirtualPath,
                added,
                removed,
                added > 0 || removed > 0,
                diffLines));
        }

        return diffs;
    }

    private static List<PullRequestDiffLineDto> ComputeLineDiff(string[] oldLines, string[] newLines)
    {
        var m = oldLines.Length;
        var n = newLines.Length;
        var dp = new int[m + 1, n + 1];

        for (var i = m - 1; i >= 0; i--)
        {
            for (var j = n - 1; j >= 0; j--)
            {
                dp[i, j] = string.Equals(oldLines[i], newLines[j], StringComparison.Ordinal)
                    ? dp[i + 1, j + 1] + 1
                    : Math.Max(dp[i + 1, j], dp[i, j + 1]);
            }
        }

        var result = new List<PullRequestDiffLineDto>();
        int x = 0, y = 0;
        while (x < m && y < n)
        {
            if (string.Equals(oldLines[x], newLines[y], StringComparison.Ordinal))
            {
                result.Add(new PullRequestDiffLineDto("context", x + 1, y + 1, oldLines[x]));
                x++;
                y++;
            }
            else if (dp[x + 1, y] >= dp[x, y + 1])
            {
                result.Add(new PullRequestDiffLineDto("del", x + 1, null, oldLines[x]));
                x++;
            }
            else
            {
                result.Add(new PullRequestDiffLineDto("add", null, y + 1, newLines[y]));
                y++;
            }
        }

        while (x < m)
        {
            result.Add(new PullRequestDiffLineDto("del", x + 1, null, oldLines[x]));
            x++;
        }

        while (y < n)
        {
            result.Add(new PullRequestDiffLineDto("add", null, y + 1, newLines[y]));
            y++;
        }

        return result;
    }

    private static string[] SplitLines(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return [];
        }

        return text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n');
    }

    private static IReadOnlyList<SubmissionCodeFileDto> DeserializeCodeSnapshot(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return [];
        }

        return JsonSerializer.Deserialize<List<SubmissionCodeFileDto>>(json, JsonOptions) ?? [];
    }

    private static SubmissionFeedbackLogDto DeserializeFeedback(string? json)
    {
        if (string.IsNullOrWhiteSpace(json))
        {
            return new SubmissionFeedbackLogDto(string.Empty, [], [], [], [], [], string.Empty, string.Empty);
        }

        return JsonSerializer.Deserialize<SubmissionFeedbackLogDto>(json, JsonOptions)
               ?? new SubmissionFeedbackLogDto(string.Empty, [], [], [], [], [], string.Empty, string.Empty);
    }
}
