using System.Text.Json;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace devex.Services;

public sealed class TaskBoardNotFoundException(string message) : Exception(message);
public sealed class TaskBoardValidationException(string message) : Exception(message);
public sealed class TaskBoardConflictException(
    string message,
    string reasonCode = "invalid_transition",
    string? currentStatus = null,
    string? subStatus = null,
    IReadOnlyList<string>? allowedStatuses = null) : Exception(message)
{
    public string ReasonCode { get; } = reasonCode;
    public string? CurrentStatus { get; } = currentStatus;
    public string? SubStatus { get; } = subStatus;
    public IReadOnlyList<string> AllowedStatuses { get; } = allowedStatuses ?? [];
}

/// <summary>
/// Manages automated task assignment on scenario enrollment (FR-10),
/// Kanban task status updates (FR-11, FR-19, FR-20, FR-21),
/// and timestamped status change history (FR-22).
/// </summary>
public sealed class SimulationTaskService
{
    private const int MaxNoteLength = 280;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true
    };

    private readonly AppDbContext _db;

    public SimulationTaskService(AppDbContext db)
    {
        _db = db;
    }

    /// <summary>
    /// Automatically assigns predefined tasks from the scenario's project brief functional requirements (FR-10)
    /// and logs initial assignment timestamps in task_status_history (FR-22).
    /// </summary>
    public async Task EnsureTasksAssignedAsync(
        Guid userId,
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        bool resetExisting = false,
        CancellationToken ct = default)
    {
        var existingTasks = await _db.SimulationTasks
            .Where(t => t.EnrollmentId == enrollment.Id)
            .ToListAsync(ct);

        if (resetExisting && existingTasks.Count > 0)
        {
            _db.SimulationTasks.RemoveRange(existingTasks);
            await _db.SaveChangesAsync(ct);
            existingTasks.Clear();
        }

        var existingReqIds = existingTasks
            .Select(t => t.RequirementId)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);

        var parsedBrief = ParseProjectBrief(scenario.ProjectBrief);
        var requirements = parsedBrief.Requirements;
        if (requirements.Count == 0)
        {
            requirements =
            [
                new ParsedRequirementItem(
                    "FR-01",
                    scenario.Title,
                    string.IsNullOrWhiteSpace(parsedBrief.Overview)
                        ? "Complete the scenario implementation according to the project brief."
                        : parsedBrief.Overview,
                    ["All scenario unit tests pass without compiler or runtime errors."])
            ];
        }

        var ticketPrefix = ExtractTicketId(scenario.TeamContext, scenario.Code);
        var totalMinutes = Math.Max(30, scenario.EstimatedMinutes);
        var totalCount = requirements.Count;
        var now = DateTimeOffset.UtcNow;
        var baseStart = enrollment.StartedAt == default ? now : enrollment.StartedAt;

        var isCompleted = enrollment.Status == EnrollmentStatus.Completed;
        var completedAt = enrollment.CompletedAt ?? now;
        var addedTasks = new List<SimulationTaskEntity>();
        var addedHistory = new List<TaskStatusHistoryEntity>();
        for (var i = 0; i < totalCount; i++)
        {
            var req = requirements[i];
            if (!existingReqIds.Add(req.Id))
            {
                continue;
            }

            var deadlineMinutes = Math.Max(15, (int)Math.Ceiling(totalMinutes * (i + 1) / (double)totalCount));
            var taskId = Guid.NewGuid();
            var taskEntity = new SimulationTaskEntity
            {
                Id = taskId,
                EnrollmentId = enrollment.Id,
                UserId = userId,
                ScenarioId = scenario.Id,
                RequirementId = req.Id,
                TaskKey = $"{ticketPrefix}-{i + 1}",
                Title = req.Title,
                Description = string.IsNullOrWhiteSpace(req.Description)
                    ? $"Deliver {req.Title} according to the scenario specification."
                    : req.Description,
                AcceptanceCriteria = JsonSerializer.Serialize(req.AcceptanceCriteria, JsonOptions),
                Status = isCompleted ? SimulationTaskStatus.Done : SimulationTaskStatus.Todo,
                SubStatus = null,
                OwnerKind = i == 0 ? SimulationTaskOwnerKind.Learner : SimulationTaskOwnerKind.Unassigned,
                IsLearnerEligible = true,
                SortOrder = i + 1,
                DueAt = baseStart.AddMinutes(deadlineMinutes),
                AssignedAt = baseStart,
                StatusChangedAt = isCompleted ? completedAt : now,
                CompletedAt = isCompleted ? completedAt : null,
                CreatedAt = now,
                UpdatedAt = now
            };
            ValidateTask(taskEntity);

            _db.SimulationTasks.Add(taskEntity);
            addedTasks.Add(taskEntity);

            var initialHistory = new TaskStatusHistoryEntity
            {
                Id = Guid.NewGuid(),
                TaskId = taskId,
                UserId = userId,
                FromStatus = null,
                ToStatus = SimulationTaskStatus.Todo,
                ChangeSource = TaskChangeSource.Manual,
                ChangedAt = baseStart,
                Note = resetExisting ? "Re-assigned on scenario re-enrollment" : "Assigned on scenario enrollment"
            };
            ValidateHistory(initialHistory);
            _db.TaskStatusHistory.Add(initialHistory);
            addedHistory.Add(initialHistory);

            if (isCompleted)
            {
                var completionHistory = new TaskStatusHistoryEntity
                {
                    Id = Guid.NewGuid(),
                    TaskId = taskId,
                    UserId = userId,
                    FromStatus = SimulationTaskStatus.Todo,
                    ToStatus = SimulationTaskStatus.Done,
                    ChangeSource = TaskChangeSource.AutoPr,
                    ChangedAt = completedAt,
                    Note = "Completed on pull request merge"
                };
                _db.TaskStatusHistory.Add(completionHistory);
                addedHistory.Add(completionHistory);
            }
        }

        var (companyCtx, teamCtx) = ParseContexts(scenario);
        var companionTickets = TeamEventScriptCatalog.GetCompanionTickets(scenario, teamCtx, companyCtx);
        for (var j = 0; j < companionTickets.Count; j++)
        {
            var tmpl = companionTickets[j];
            if (!existingReqIds.Add(tmpl.RequirementId))
            {
                continue;
            }

            var teammateTaskId = Guid.NewGuid();
            var initialStatus = isCompleted ? SimulationTaskStatus.Done : tmpl.InitialStatus;
            var teammateTask = new SimulationTaskEntity
            {
                Id = teammateTaskId,
                EnrollmentId = enrollment.Id,
                UserId = userId,
                ScenarioId = scenario.Id,
                RequirementId = tmpl.RequirementId,
                TaskKey = $"{ticketPrefix}-T{j + 1}",
                Title = tmpl.Title,
                Description = tmpl.Description,
                AcceptanceCriteria = "[]",
                Status = initialStatus,
                SubStatus = null,
                OwnerKind = SimulationTaskOwnerKind.Teammate,
                IsLearnerEligible = false,
                AssigneePersonaId = tmpl.Assignee.Role,
                AssigneeName = tmpl.Assignee.Name,
                AssigneeTitle = tmpl.Assignee.Title,
                AssigneeInitials = tmpl.Assignee.AvatarInitials,
                ScriptStage = "kickoff",
                SortOrder = totalCount + j + 1,
                DueAt = baseStart.AddMinutes(totalMinutes),
                AssignedAt = baseStart,
                StatusChangedAt = isCompleted ? completedAt : now,
                CompletedAt = isCompleted ? completedAt : null,
                CreatedAt = now,
                UpdatedAt = now
            };
            ValidateTask(teammateTask);
            _db.SimulationTasks.Add(teammateTask);
            addedTasks.Add(teammateTask);

            var mateHistory = new TaskStatusHistoryEntity
            {
                Id = Guid.NewGuid(),
                TaskId = teammateTaskId,
                UserId = userId,
                FromStatus = null,
                ToStatus = initialStatus,
                ChangeSource = TaskChangeSource.TeamScript,
                ActorName = tmpl.Assignee.Name,
                ActorRole = tmpl.Assignee.Role,
                ChangedAt = isCompleted ? completedAt : baseStart,
                Note = isCompleted ? "Completed with sprint" : $"Assigned to {tmpl.Assignee.Name}"
            };
            ValidateHistory(mateHistory);
            _db.TaskStatusHistory.Add(mateHistory);
            addedHistory.Add(mateHistory);
        }

        if (addedTasks.Count > 0)
        {
            try
            {
                await _db.SaveChangesAsync(ct);
            }
            catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                // A concurrent request backfilled tasks for the same enrollment; detach our duplicates and continue.
                foreach (var h in addedHistory)
                {
                    _db.Entry(h).State = EntityState.Detached;
                }
                foreach (var t in addedTasks)
                {
                    _db.Entry(t).State = EntityState.Detached;
                }
            }
        }
    }

    /// <summary>
    /// Moves any remaining non-done tasks for a completed enrollment to Done and logs timestamps (FR-22).
    /// </summary>
    public async Task MarkAllDoneForEnrollmentAsync(
        Guid userId,
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        string? note = null,
        string changeSource = TaskChangeSource.AutoPr,
        string? actorName = null,
        string? actorRole = null,
        CancellationToken ct = default)
    {
        if (!TaskChangeSource.IsValid(changeSource))
        {
            throw new TaskBoardValidationException($"Invalid change source '{changeSource}'.");
        }

        await EnsureTasksAssignedAsync(userId, enrollment, scenario, resetExisting: false, ct);

        var openTasks = await _db.SimulationTasks
            .Where(t => t.EnrollmentId == enrollment.Id && t.UserId == userId && t.Status != SimulationTaskStatus.Done)
            .ToListAsync(ct);

        if (openTasks.Count == 0)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var completedAt = enrollment.CompletedAt ?? now;
        var transitionNote = string.IsNullOrWhiteSpace(note) ? "Completed on pull request merge" : note.Trim();

        foreach (var task in openTasks)
        {
            var source = task.IsLearnerEligible ? changeSource : TaskChangeSource.TeamScript;
            ApplyTaskMove(task, SimulationTaskStatus.Done, null, source, completedAt, transitionNote, actorName, actorRole);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task<SimulationTaskDto?> AutoTransitionOnDraftSavedAsync(
        Guid userId,
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        Guid? activeTaskId,
        CancellationToken ct = default)
    {
        if (enrollment.Status is EnrollmentStatus.Completed or EnrollmentStatus.Dropped)
        {
            return null;
        }

        await EnsureTasksAssignedAsync(userId, enrollment, scenario, resetExisting: false, ct);

        var eligibleTasks = await _db.SimulationTasks
            .Where(t => t.EnrollmentId == enrollment.Id && t.UserId == userId && t.IsLearnerEligible)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.CreatedAt)
            .ToListAsync(ct);

        if (eligibleTasks.Count == 0)
        {
            return null;
        }

        var target = activeTaskId.HasValue
            ? eligibleTasks.FirstOrDefault(t => t.Id == activeTaskId.Value)
            : null;

        target ??= eligibleTasks
            .Where(t => t.Status == SimulationTaskStatus.InProgress)
            .OrderByDescending(t => t.StatusChangedAt)
            .ThenBy(t => t.SortOrder)
            .FirstOrDefault();

        target ??= eligibleTasks.FirstOrDefault(t => t.Status == SimulationTaskStatus.Todo);

        if (target is null)
        {
            return null;
        }

        if (target.Status == SimulationTaskStatus.Todo)
        {
            ApplyTaskMove(
                target,
                SimulationTaskStatus.InProgress,
                null,
                TaskChangeSource.AutoDraft,
                DateTimeOffset.UtcNow,
                "Started coding in Workspace",
                actorRole: PullRequestConstants.AuthorRoles.Learner);
            await _db.SaveChangesAsync(ct);
        }

        var history = await _db.TaskStatusHistory
            .AsNoTracking()
            .Where(h => h.TaskId == target.Id)
            .OrderByDescending(h => h.ChangedAt)
            .ToListAsync(ct);

        return MapTask(target, history.Select(MapHistory).ToList());
    }

    public async Task AutoTransitionOnSubmissionAsync(
        Guid userId,
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        int attemptNumber,
        CancellationToken ct = default)
    {
        if (enrollment.Status is EnrollmentStatus.Completed or EnrollmentStatus.Dropped)
        {
            return;
        }

        await EnsureTasksAssignedAsync(userId, enrollment, scenario, resetExisting: false, ct);

        var eligibleTasks = await _db.SimulationTasks
            .Where(t => t.EnrollmentId == enrollment.Id
                        && t.UserId == userId
                        && t.IsLearnerEligible
                        && t.Status != SimulationTaskStatus.Done)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.CreatedAt)
            .ToListAsync(ct);

        var targets = eligibleTasks.Where(t => t.Status == SimulationTaskStatus.InProgress).ToList();
        if (targets.Count == 0)
        {
            var firstTodo = eligibleTasks.FirstOrDefault(t => t.Status == SimulationTaskStatus.Todo);
            if (firstTodo is not null)
            {
                targets.Add(firstTodo);
            }
        }

        if (targets.Count == 0)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var note = $"Submitted attempt #{attemptNumber} for evaluation";

        foreach (var task in targets)
        {
            ApplyTaskMove(
                task,
                SimulationTaskStatus.InReview,
                null,
                TaskChangeSource.AutoSubmission,
                now,
                note,
                actorRole: PullRequestConstants.AuthorRoles.Learner);
        }

        await _db.SaveChangesAsync(ct);
    }

    public async Task AutoTransitionOnPullRequestReviewAsync(
        Guid userId,
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        int prNumber,
        int pushCount,
        bool approved,
        bool isNewPr,
        string reviewerName,
        CancellationToken ct = default)
    {
        if (enrollment.Status is EnrollmentStatus.Completed or EnrollmentStatus.Dropped)
        {
            return;
        }

        await EnsureTasksAssignedAsync(userId, enrollment, scenario, resetExisting: false, ct);

        var openLearnerTasks = await _db.SimulationTasks
            .Where(t => t.EnrollmentId == enrollment.Id
                        && t.UserId == userId
                        && t.IsLearnerEligible
                        && t.Status != SimulationTaskStatus.Done)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.CreatedAt)
            .ToListAsync(ct);

        if (openLearnerTasks.Count == 0)
        {
            return;
        }

        var now = DateTimeOffset.UtcNow;
        var prNote = isNewPr ? $"Opened PR #{prNumber}" : $"Pushed update #{pushCount} to PR #{prNumber}";
        var reviewer = string.IsNullOrWhiteSpace(reviewerName) ? "Tech Lead" : reviewerName.Trim();
        var changed = false;

        foreach (var task in openLearnerTasks)
        {
            if (task.Status != SimulationTaskStatus.InReview)
            {
                ApplyTaskMove(
                    task,
                    SimulationTaskStatus.InReview,
                    null,
                    TaskChangeSource.AutoPr,
                    now,
                    prNote,
                    actorRole: PullRequestConstants.AuthorRoles.Learner);
                changed = true;
            }

            if (!approved)
            {
                ApplyTaskMove(
                    task,
                    SimulationTaskStatus.InProgress,
                    SimulationTaskSubStatus.ChangesRequested,
                    TaskChangeSource.AutoPr,
                    now.AddMilliseconds(10),
                    $"Changes requested on PR #{prNumber} (push #{pushCount})",
                    reviewer,
                    PullRequestConstants.AuthorRoles.TechLead);
                changed = true;
            }
        }

        if (changed)
        {
            await _db.SaveChangesAsync(ct);
        }
    }

    public async Task<TaskBoardResponse?> GetBoardAsync(
        Guid userId,
        string scenarioIdOrCode,
        CancellationToken ct = default)
    {
        var scenario = await FindPublishedScenarioAsync(scenarioIdOrCode, ct);
        if (scenario is null)
        {
            return null;
        }

        var enrollment = await _db.SimulationEnrollments
            .FirstOrDefaultAsync(e => e.UserId == userId && e.ScenarioId == scenario.Id, ct);

        if (enrollment is null || enrollment.Status == EnrollmentStatus.Dropped)
        {
            return null;
        }

        // Backfill tasks for learners who enrolled before automated task assignment shipped,
        // and sync completed enrollments so all tasks appear in Done.
        if (enrollment.Status == EnrollmentStatus.Completed)
        {
            await MarkAllDoneForEnrollmentAsync(userId, enrollment, scenario, "Completed on pull request merge", ct: ct);
        }
        else
        {
            var hasTasks = await _db.SimulationTasks
                .AsNoTracking()
                .AnyAsync(t => t.EnrollmentId == enrollment.Id, ct);

            var hasTeammateTasks = hasTasks && await _db.SimulationTasks
                .AsNoTracking()
                .AnyAsync(t => t.EnrollmentId == enrollment.Id && t.OwnerKind == SimulationTaskOwnerKind.Teammate, ct);

            if (!hasTasks || !hasTeammateTasks)
            {
                await EnsureTasksAssignedAsync(userId, enrollment, scenario, resetExisting: false, ct);
            }
        }

        var tasks = await _db.SimulationTasks
            .AsNoTracking()
            .Where(t => t.EnrollmentId == enrollment.Id)
            .OrderBy(t => t.SortOrder)
            .ThenBy(t => t.CreatedAt)
            .ToListAsync(ct);

        var taskIds = tasks.Select(t => t.Id).ToList();
        var historyRows = taskIds.Count == 0
            ? []
            : await _db.TaskStatusHistory
                .AsNoTracking()
                .Where(h => taskIds.Contains(h.TaskId))
                .OrderByDescending(h => h.ChangedAt)
                .ToListAsync(ct);

        var historyByTask = historyRows
            .GroupBy(h => h.TaskId)
            .ToDictionary(
                g => g.Key,
                g => (IReadOnlyList<TaskStatusHistoryItemDto>)g.Select(MapHistory).ToList());

        var taskDtos = tasks
            .Select(t => MapTask(t, historyByTask.GetValueOrDefault(t.Id, [])))
            .ToList();

        var learnerProgress = ComputeProgress(tasks);
        var squadProgress = ComputeProgressFromStatuses(tasks.Select(t => t.Status).ToList());
        var isReadOnlyArchive = enrollment.Status == EnrollmentStatus.Completed;
        var activeTaskId = ResolveActiveTaskId(tasks);
        var scenarioSummary = MapScenarioSummary(scenario, enrollment);
        var enrollmentSummary = EnrollmentService.MapSummary(enrollment);

        return new TaskBoardResponse(
            scenarioSummary,
            enrollmentSummary,
            learnerProgress,
            taskDtos,
            isReadOnlyArchive,
            activeTaskId,
            squadProgress);
    }

    public async Task<TaskStatusUpdateResponse> UpdateStatusAsync(
        Guid userId,
        string scenarioIdOrCode,
        Guid taskId,
        string newStatus,
        string? note,
        string? subStatus = null,
        bool clearSubStatus = false,
        CancellationToken ct = default)
    {
        if (!SimulationTaskStatus.TryNormalize(newStatus, out var normalizedStatus))
        {
            throw new TaskBoardValidationException(
                "Status must be one of: todo, in_progress, in_review, done.");
        }

        if (!SimulationTaskSubStatus.TryNormalize(subStatus, out var normalizedSubStatus))
        {
            throw new TaskBoardValidationException(
                "Sub-status must be one of: changes_requested, blocked.");
        }

        if (normalizedSubStatus is not null && normalizedStatus != SimulationTaskStatus.InProgress)
        {
            throw new TaskBoardValidationException(
                "Sub-status can only be applied while a task is In Progress.");
        }

        var trimmedNote = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
        if (trimmedNote is not null && trimmedNote.Length > MaxNoteLength)
        {
            throw new TaskBoardValidationException(
                $"Status note cannot exceed {MaxNoteLength} characters.");
        }

        var scenario = await FindPublishedScenarioAsync(scenarioIdOrCode, ct)
            ?? throw new TaskBoardNotFoundException("Scenario not found.");

        var enrollment = await _db.SimulationEnrollments
            .FirstOrDefaultAsync(e => e.UserId == userId && e.ScenarioId == scenario.Id, ct);

        if (enrollment is null)
        {
            throw new TaskBoardNotFoundException("You are not enrolled in this scenario.");
        }

        if (enrollment.Status == EnrollmentStatus.Dropped)
        {
            throw new TaskBoardConflictException(
                "Cannot update tasks for a dropped simulation.",
                "enrollment_dropped");
        }

        var task = await _db.SimulationTasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.EnrollmentId == enrollment.Id && t.UserId == userId, ct)
            ?? throw new TaskBoardNotFoundException("Task not found.");

        if (enrollment.Status == EnrollmentStatus.Completed)
        {
            throw new TaskBoardConflictException(
                "This scenario is completed and archived in read-only mode.",
                "archive_read_only",
                task.Status,
                task.SubStatus,
                []);
        }

        if (task.OwnerKind == SimulationTaskOwnerKind.Teammate)
        {
            var ownerLabel = string.IsNullOrWhiteSpace(task.AssigneeName) ? "a teammate" : task.AssigneeName;
            throw new TaskBoardConflictException(
                $"This ticket is assigned to {ownerLabel} and updates automatically with sprint events.",
                "teammate_owned",
                task.Status,
                task.SubStatus,
                []);
        }

        var hasWork = task.Status == SimulationTaskStatus.InProgress && normalizedStatus == SimulationTaskStatus.InReview
            && await HasWorkspaceWorkAsync(userId, scenario.Id, ct);

        var targetSubStatus = ValidateManualMove(task, normalizedStatus, normalizedSubStatus, clearSubStatus, hasWork);
        var statusChanged = !string.Equals(task.Status, normalizedStatus, StringComparison.Ordinal);
        var subStatusChanged = !string.Equals(task.SubStatus, targetSubStatus, StringComparison.Ordinal);
        var autoResumed = false;
        var now = DateTimeOffset.UtcNow;

        if (enrollment.Status == EnrollmentStatus.Paused)
        {
            enrollment.Status = EnrollmentStatus.Active;
            enrollment.ResumedAt = now;
            enrollment.PausedAt = null;
            enrollment.UpdatedAt = now;
            autoResumed = true;
        }

        if (statusChanged || subStatusChanged || autoResumed)
        {
            if (statusChanged || subStatusChanged)
            {
                ApplyTaskMove(
                    task,
                    normalizedStatus,
                    targetSubStatus,
                    TaskChangeSource.Manual,
                    now,
                    trimmedNote,
                    actorRole: PullRequestConstants.AuthorRoles.Learner);
            }

            await _db.SaveChangesAsync(ct);
        }

        var allTasks = await _db.SimulationTasks
            .AsNoTracking()
            .Where(t => t.EnrollmentId == enrollment.Id)
            .ToListAsync(ct);

        var historyRows = await _db.TaskStatusHistory
            .AsNoTracking()
            .Where(h => h.TaskId == task.Id)
            .OrderByDescending(h => h.ChangedAt)
            .ToListAsync(ct);
        var history = historyRows.Select(MapHistory).ToList();
        var progress = ComputeProgress(allTasks);
        var message = BuildUpdateMessage(task.TaskKey, normalizedStatus, targetSubStatus, statusChanged, subStatusChanged);

        return new TaskStatusUpdateResponse(MapTask(task, history), progress, message, AutoResumed: autoResumed);
    }

    public async Task<TaskStatusUpdateResponse> ClaimTaskAsync(
        Guid userId,
        string scenarioIdOrCode,
        Guid taskId,
        CancellationToken ct = default)
    {
        var scenario = await FindPublishedScenarioAsync(scenarioIdOrCode, ct)
            ?? throw new TaskBoardNotFoundException("Scenario not found.");

        var enrollment = await _db.SimulationEnrollments
            .FirstOrDefaultAsync(e => e.UserId == userId && e.ScenarioId == scenario.Id, ct)
            ?? throw new TaskBoardNotFoundException("You are not enrolled in this scenario.");

        if (enrollment.Status == EnrollmentStatus.Dropped)
        {
            throw new TaskBoardConflictException(
                "Cannot update tasks for a dropped simulation.",
                "enrollment_dropped");
        }

        if (enrollment.Status == EnrollmentStatus.Completed)
        {
            throw new TaskBoardConflictException(
                "This scenario is completed and archived in read-only mode.",
                "archive_read_only");
        }

        var task = await _db.SimulationTasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.EnrollmentId == enrollment.Id && t.UserId == userId, ct)
            ?? throw new TaskBoardNotFoundException("Task not found.");

        if (task.OwnerKind == SimulationTaskOwnerKind.Teammate)
        {
            throw new TaskBoardConflictException(
                "Teammate tickets cannot be claimed.",
                "teammate_owned",
                task.Status,
                task.SubStatus,
                []);
        }

        var now = DateTimeOffset.UtcNow;
        var autoResumed = false;
        if (enrollment.Status == EnrollmentStatus.Paused)
        {
            enrollment.Status = EnrollmentStatus.Active;
            enrollment.ResumedAt = now;
            enrollment.PausedAt = null;
            enrollment.UpdatedAt = now;
            autoResumed = true;
        }

        var ownerChanged = task.OwnerKind != SimulationTaskOwnerKind.Learner;
        if (ownerChanged)
        {
            task.OwnerKind = SimulationTaskOwnerKind.Learner;
            task.IsLearnerEligible = true;
            task.AssignedAt = now;
            task.UpdatedAt = now;
            ValidateTask(task);

            var entry = new TaskStatusHistoryEntity
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                UserId = userId,
                FromStatus = task.Status,
                ToStatus = task.Status,
                SubStatus = task.SubStatus,
                ChangeSource = TaskChangeSource.Claim,
                ActorRole = PullRequestConstants.AuthorRoles.Learner,
                ChangedAt = now,
                Note = "Assigned to you"
            };
            ValidateHistory(entry);
            _db.TaskStatusHistory.Add(entry);
        }

        if (ownerChanged || autoResumed)
        {
            await _db.SaveChangesAsync(ct);
        }

        return await BuildTaskUpdateResponseAsync(enrollment.Id, task, $"{task.TaskKey} assigned to you.", autoResumed, ct);
    }

    public async Task<TaskStatusUpdateResponse> UnassignTaskAsync(
        Guid userId,
        string scenarioIdOrCode,
        Guid taskId,
        CancellationToken ct = default)
    {
        var scenario = await FindPublishedScenarioAsync(scenarioIdOrCode, ct)
            ?? throw new TaskBoardNotFoundException("Scenario not found.");

        var enrollment = await _db.SimulationEnrollments
            .FirstOrDefaultAsync(e => e.UserId == userId && e.ScenarioId == scenario.Id, ct)
            ?? throw new TaskBoardNotFoundException("You are not enrolled in this scenario.");

        if (enrollment.Status == EnrollmentStatus.Dropped)
        {
            throw new TaskBoardConflictException(
                "Cannot update tasks for a dropped simulation.",
                "enrollment_dropped");
        }

        if (enrollment.Status == EnrollmentStatus.Completed)
        {
            throw new TaskBoardConflictException(
                "This scenario is completed and archived in read-only mode.",
                "archive_read_only");
        }

        var task = await _db.SimulationTasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.EnrollmentId == enrollment.Id && t.UserId == userId, ct)
            ?? throw new TaskBoardNotFoundException("Task not found.");

        if (task.OwnerKind == SimulationTaskOwnerKind.Teammate)
        {
            throw new TaskBoardConflictException(
                "Teammate tickets cannot be unassigned.",
                "teammate_owned",
                task.Status,
                task.SubStatus,
                []);
        }

        if (task.Status != SimulationTaskStatus.Todo)
        {
            throw new TaskBoardConflictException(
                "Tickets can only be unassigned while in To Do.",
                "unassign_requires_todo",
                task.Status,
                task.SubStatus,
                [SimulationTaskStatus.Todo]);
        }

        var now = DateTimeOffset.UtcNow;
        var autoResumed = false;
        if (enrollment.Status == EnrollmentStatus.Paused)
        {
            enrollment.Status = EnrollmentStatus.Active;
            enrollment.ResumedAt = now;
            enrollment.PausedAt = null;
            enrollment.UpdatedAt = now;
            autoResumed = true;
        }

        var ownerChanged = task.OwnerKind != SimulationTaskOwnerKind.Unassigned;
        if (ownerChanged)
        {
            task.OwnerKind = SimulationTaskOwnerKind.Unassigned;
            task.IsLearnerEligible = true;
            task.UpdatedAt = now;
            ValidateTask(task);

            var entry = new TaskStatusHistoryEntity
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                UserId = userId,
                FromStatus = task.Status,
                ToStatus = task.Status,
                SubStatus = task.SubStatus,
                ChangeSource = TaskChangeSource.Manual,
                ActorRole = PullRequestConstants.AuthorRoles.Learner,
                ChangedAt = now,
                Note = "Unassigned back to backlog"
            };
            ValidateHistory(entry);
            _db.TaskStatusHistory.Add(entry);
        }

        if (ownerChanged || autoResumed)
        {
            await _db.SaveChangesAsync(ct);
        }

        return await BuildTaskUpdateResponseAsync(enrollment.Id, task, $"{task.TaskKey} unassigned.", autoResumed, ct);
    }

    private async Task<TaskStatusUpdateResponse> BuildTaskUpdateResponseAsync(
        Guid enrollmentId,
        SimulationTaskEntity task,
        string message,
        bool autoResumed,
        CancellationToken ct)
    {
        var allTasks = await _db.SimulationTasks
            .AsNoTracking()
            .Where(t => t.EnrollmentId == enrollmentId)
            .ToListAsync(ct);

        var historyRows = await _db.TaskStatusHistory
            .AsNoTracking()
            .Where(h => h.TaskId == task.Id)
            .OrderByDescending(h => h.ChangedAt)
            .ToListAsync(ct);

        return new TaskStatusUpdateResponse(
            MapTask(task, historyRows.Select(MapHistory).ToList()),
            ComputeProgress(allTasks),
            message,
            AutoResumed: autoResumed);
    }

    public static async Task AdvanceTeammateTicketsForStageAsync(
        AppDbContext db,
        Guid enrollmentId,
        string stage,
        CancellationToken ct = default)
    {
        var mateTasks = await db.SimulationTasks
            .Where(t => t.EnrollmentId == enrollmentId && t.OwnerKind == SimulationTaskOwnerKind.Teammate)
            .ToListAsync(ct);

        if (mateTasks.Count == 0) return;

        var now = DateTimeOffset.UtcNow;
        var changed = false;

        foreach (var task in mateTasks)
        {
            string? targetStatus = null;
            string? note = null;

            if (stage == "first_draft_saved" && task.AssigneePersonaId == TeamFeedConstants.PersonaRoles.TechLead && task.Status == SimulationTaskStatus.Todo)
            {
                targetStatus = SimulationTaskStatus.InProgress;
                note = "Started review prep after first draft save";
            }
            else if (stage == "all_tests_passed")
            {
                if (task.AssigneePersonaId == TeamFeedConstants.PersonaRoles.TechLead && task.Status != SimulationTaskStatus.Done && task.Status != SimulationTaskStatus.InReview)
                {
                    targetStatus = SimulationTaskStatus.InReview;
                    note = "Ready for PR review";
                }
                else if (task.AssigneePersonaId == TeamFeedConstants.PersonaRoles.QaTester && task.Status == SimulationTaskStatus.Todo)
                {
                    targetStatus = SimulationTaskStatus.InProgress;
                    note = "Running regression checks";
                }
            }
            else if (stage == "pr_merged" && task.Status != SimulationTaskStatus.Done)
            {
                targetStatus = SimulationTaskStatus.Done;
                note = "Completed on pull request merge";
            }

            if (targetStatus is null || targetStatus == task.Status) continue;

            var fromStatus = task.Status;
            task.Status = targetStatus;
            task.SubStatus = null;
            task.ScriptStage = stage;
            task.StatusChangedAt = now;
            task.CompletedAt = targetStatus == SimulationTaskStatus.Done ? now : null;
            task.UpdatedAt = now;

            db.TaskStatusHistory.Add(new TaskStatusHistoryEntity
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                UserId = task.UserId,
                FromStatus = fromStatus,
                ToStatus = targetStatus,
                ChangeSource = TaskChangeSource.TeamScript,
                ActorName = task.AssigneeName,
                ActorRole = task.AssigneePersonaId,
                ChangedAt = now,
                Note = note
            });
            changed = true;
        }

        if (changed)
        {
            await db.SaveChangesAsync(ct);
        }
    }

    private static (ScenarioCompanyContextDto Company, ScenarioTeamContextDto Team) ParseContexts(ScenarioEntity scenario)
    {
        var company = new ScenarioCompanyContextDto(string.Empty, string.Empty, string.Empty, string.Empty);
        var team = new ScenarioTeamContextDto(string.Empty, string.Empty, string.Empty, string.Empty);
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(scenario.CompanyContext) ? "{}" : scenario.CompanyContext);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                company = new ScenarioCompanyContextDto(
                    root.TryGetProperty("name", out var n) ? n.GetString() ?? "" : "",
                    root.TryGetProperty("location", out var l) ? l.GetString() ?? "" : "",
                    root.TryGetProperty("industry", out var i) ? i.GetString() ?? "" : "",
                    root.TryGetProperty("summary", out var s) ? s.GetString() ?? "" : "");
            }
        }
        catch (JsonException) { }
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(scenario.TeamContext) ? "{}" : scenario.TeamContext);
            var root = doc.RootElement;
            if (root.ValueKind == JsonValueKind.Object)
            {
                team = new ScenarioTeamContextDto(
                    root.TryGetProperty("squadName", out var sq) ? sq.GetString() ?? "" : "",
                    root.TryGetProperty("leadRole", out var lr) ? lr.GetString() ?? "" : "",
                    root.TryGetProperty("ticketId", out var tid) ? tid.GetString() ?? "" : "",
                    root.TryGetProperty("sprintGoal", out var sg) ? sg.GetString() ?? "" : "");
            }
        }
        catch (JsonException) { }
        return (company, team);
    }

    public async Task<IReadOnlyList<TaskStatusHistoryItemDto>?> GetTaskHistoryAsync(
        Guid userId,
        string scenarioIdOrCode,
        Guid taskId,
        CancellationToken ct = default)
    {
        var scenario = await FindPublishedScenarioAsync(scenarioIdOrCode, ct);
        if (scenario is null)
        {
            return null;
        }

        var exists = await _db.SimulationTasks
            .AsNoTracking()
            .AnyAsync(t => t.Id == taskId && t.UserId == userId && t.ScenarioId == scenario.Id, ct);

        if (!exists)
        {
            return null;
        }

        var historyRows = await _db.TaskStatusHistory
            .AsNoTracking()
            .Where(h => h.TaskId == taskId)
            .OrderByDescending(h => h.ChangedAt)
            .ToListAsync(ct);
        return historyRows.Select(MapHistory).ToList();
    }

    public async Task<IReadOnlyList<TaskActivityTimelineItemDto>?> GetTaskTimelineAsync(
        Guid userId,
        string scenarioIdOrCode,
        Guid taskId,
        CancellationToken ct = default)
    {
        var scenario = await FindPublishedScenarioAsync(scenarioIdOrCode, ct);
        if (scenario is null)
        {
            return null;
        }

        var task = await _db.SimulationTasks
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == taskId && t.UserId == userId && t.ScenarioId == scenario.Id, ct);

        if (task is null)
        {
            return null;
        }

        var timeline = new List<TaskActivityTimelineItemDto>();

        var historyRows = await _db.TaskStatusHistory
            .AsNoTracking()
            .Where(h => h.TaskId == task.Id)
            .ToListAsync(ct);

        foreach (var h in historyRows)
        {
            timeline.Add(new TaskActivityTimelineItemDto(
                h.Id,
                "status_change",
                h.ChangedAt,
                FormatHistoryTitle(h),
                h.Note,
                h.FromStatus,
                h.ToStatus,
                h.SubStatus,
                h.ChangeSource,
                h.ActorName,
                h.ActorRole));
        }

        if (task.IsLearnerEligible)
        {
            var submissions = await _db.TaskSubmissions
                .AsNoTracking()
                .Where(s => s.UserId == userId && s.ScenarioId == scenario.Id)
                .Select(s => new
                {
                    s.Id,
                    s.AttemptNumber,
                    s.Status,
                    s.Score,
                    s.PassedTests,
                    s.TotalTests,
                    s.RevisionNote,
                    s.CreatedAt
                })
                .ToListAsync(ct);

            foreach (var sub in submissions)
            {
                var summary = $"{sub.PassedTests}/{sub.TotalTests} tests passed, score {sub.Score}/100";
                if (!string.IsNullOrWhiteSpace(sub.RevisionNote))
                {
                    summary += $" - {sub.RevisionNote}";
                }

                timeline.Add(new TaskActivityTimelineItemDto(
                    sub.Id,
                    "submission",
                    sub.CreatedAt,
                    $"Submission attempt #{sub.AttemptNumber}",
                    summary,
                    ActorRole: PullRequestConstants.AuthorRoles.Learner,
                    Verdict: sub.Status));
            }

            var pr = await _db.SimulatedPullRequests
                .AsNoTracking()
                .Where(p => p.UserId == userId && p.ScenarioId == scenario.Id)
                .Select(p => new { p.Id, p.PrNumber })
                .FirstOrDefaultAsync(ct);

            if (pr is not null)
            {
                var prComments = await _db.PullRequestComments
                    .AsNoTracking()
                    .Where(c => c.PullRequestId == pr.Id
                                && (c.CommentKind == PullRequestConstants.CommentKinds.ReviewSummary
                                    || c.CommentKind == PullRequestConstants.CommentKinds.Reply))
                    .ToListAsync(ct);

                foreach (var c in prComments)
                {
                    var kindLabel = c.CommentKind == PullRequestConstants.CommentKinds.ReviewSummary ? "review" : "reply";
                    timeline.Add(new TaskActivityTimelineItemDto(
                        c.Id,
                        "pr_review",
                        c.CreatedAt,
                        $"PR #{pr.PrNumber} {kindLabel}",
                        c.Body,
                        ActorName: c.AuthorName,
                        ActorRole: c.AuthorRole,
                        Verdict: c.Verdict));
                }
            }
        }

        var teamMessages = await _db.TeamFeedMessages
            .AsNoTracking()
            .Where(m => m.EnrollmentId == task.EnrollmentId)
            .Select(m => new { m.Id, m.AuthorName, m.PersonaRole, m.Body, m.CreatedAt })
            .ToListAsync(ct);

        foreach (var msg in teamMessages)
        {
            if (string.IsNullOrWhiteSpace(task.TaskKey)
                || !msg.Body.Contains(task.TaskKey, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            timeline.Add(new TaskActivityTimelineItemDto(
                Id: msg.Id,
                "team_message",
                msg.CreatedAt,
                "Mentioned in Team Chat",
                msg.Body,
                ActorName: msg.AuthorName,
                ActorRole: msg.PersonaRole));
        }

        return timeline
            .OrderByDescending(item => item.OccurredAt)
            .ToList();
    }

    public async Task<TaskBoardProgressDto?> GetProgressSummaryAsync(
        Guid userId,
        Guid scenarioId,
        CancellationToken ct = default)
    {
        var enrollment = await _db.SimulationEnrollments
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == userId && e.ScenarioId == scenarioId && e.Status != EnrollmentStatus.Dropped, ct);

        if (enrollment is null)
        {
            return null;
        }

        var tasks = await _db.SimulationTasks
            .AsNoTracking()
            .Where(t => t.EnrollmentId == enrollment.Id)
            .Select(t => new { t.Status, t.IsLearnerEligible })
            .ToListAsync(ct);

        var eligibleStatuses = tasks
            .Where(t => t.IsLearnerEligible)
            .Select(t => t.Status)
            .ToList();

        if (tasks.Count == 0 || (enrollment.Status == EnrollmentStatus.Completed && eligibleStatuses.Any(s => s != SimulationTaskStatus.Done)))
        {
            var scenario = await _db.Scenarios
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == scenarioId, ct);

            if (scenario is not null)
            {
                if (enrollment.Status == EnrollmentStatus.Completed)
                {
                    await MarkAllDoneForEnrollmentAsync(userId, enrollment, scenario, "Completed on pull request merge", ct: ct);
                }
                else
                {
                    await EnsureTasksAssignedAsync(userId, enrollment, scenario, resetExisting: false, ct);
                }

                eligibleStatuses = await _db.SimulationTasks
                    .AsNoTracking()
                    .Where(t => t.EnrollmentId == enrollment.Id && t.IsLearnerEligible)
                    .Select(t => t.Status)
                    .ToListAsync(ct);
            }
        }

        return ComputeProgressFromStatuses(eligibleStatuses);
    }

    public async Task<IReadOnlyList<TaskBoardSwitcherItemDto>> ListEnrolledBoardOptionsAsync(
        Guid userId,
        CancellationToken ct = default)
    {
        var rows = await _db.SimulationEnrollments
            .AsNoTracking()
            .Where(e => e.UserId == userId
                        && e.Status != EnrollmentStatus.Dropped
                        && e.Scenario != null
                        && e.Scenario.IsPublished)
            .OrderByDescending(e => e.UpdatedAt)
            .Select(e => new
            {
                e.Status,
                e.UpdatedAt,
                Code = e.Scenario!.Code,
                TeamContext = e.Scenario.TeamContext,
                Title = e.Scenario.Title
            })
            .ToListAsync(ct);

        return rows
            .OrderBy(e => e.Status switch
            {
                EnrollmentStatus.Active => 0,
                EnrollmentStatus.Paused => 1,
                _ => 2
            })
            .ThenByDescending(e => e.UpdatedAt)
            .Select(e => new TaskBoardSwitcherItemDto(
                e.Code,
                ExtractTicketId(e.TeamContext, e.Code),
                e.Title,
                e.Status.ToDbString()))
            .ToList();
    }

    private static TaskBoardProgressDto ComputeProgress(IReadOnlyList<SimulationTaskEntity> tasks) =>
        ComputeProgressFromStatuses(tasks.Where(t => t.IsLearnerEligible).Select(t => t.Status).ToList());

    private static Guid? ResolveActiveTaskId(IReadOnlyList<SimulationTaskEntity> tasks)
    {
        var eligible = tasks.Where(t => t.IsLearnerEligible).ToList();
        if (eligible.Count == 0)
        {
            return null;
        }

        var inProgress = eligible
            .Where(t => t.Status == SimulationTaskStatus.InProgress)
            .OrderByDescending(t => t.StatusChangedAt)
            .ThenBy(t => t.SortOrder)
            .FirstOrDefault();
        if (inProgress is not null) return inProgress.Id;

        var inReview = eligible
            .Where(t => t.Status == SimulationTaskStatus.InReview)
            .OrderBy(t => t.SortOrder)
            .FirstOrDefault();
        if (inReview is not null) return inReview.Id;

        var todo = eligible
            .Where(t => t.Status == SimulationTaskStatus.Todo)
            .OrderBy(t => t.SortOrder)
            .FirstOrDefault();
        return todo?.Id ?? eligible[0].Id;
    }

    private async Task<bool> HasWorkspaceWorkAsync(Guid userId, Guid scenarioId, CancellationToken ct)
    {
        var hasDraft = await _db.WorkspaceCodeDrafts
            .AsNoTracking()
            .AnyAsync(d => d.UserId == userId && d.ScenarioId == scenarioId, ct);
        if (hasDraft) return true;

        return await _db.TaskSubmissions
            .AsNoTracking()
            .AnyAsync(s => s.UserId == userId && s.ScenarioId == scenarioId, ct);
    }

    private void ApplyTaskMove(
        SimulationTaskEntity task,
        string toStatus,
        string? subStatus,
        string source,
        DateTimeOffset at,
        string? note = null,
        string? actorName = null,
        string? actorRole = null)
    {
        var fromStatus = task.Status;
        var finalSource = source;

        if (toStatus == SimulationTaskStatus.InProgress && task.OwnerKind == SimulationTaskOwnerKind.Unassigned)
        {
            task.OwnerKind = SimulationTaskOwnerKind.Learner;
            task.IsLearnerEligible = true;
            task.AssignedAt = at;
            if (source == TaskChangeSource.Manual)
            {
                finalSource = TaskChangeSource.Claim;
            }
        }

        task.Status = toStatus;
        task.SubStatus = toStatus == SimulationTaskStatus.InProgress ? subStatus : null;
        task.StatusChangedAt = at;
        task.CompletedAt = toStatus == SimulationTaskStatus.Done ? at : null;
        task.UpdatedAt = at;
        ValidateTask(task);

        var entry = new TaskStatusHistoryEntity
        {
            Id = Guid.NewGuid(),
            TaskId = task.Id,
            UserId = task.UserId,
            FromStatus = fromStatus,
            ToStatus = toStatus,
            SubStatus = task.SubStatus,
            ChangeSource = finalSource,
            ActorName = actorName,
            ActorRole = actorRole,
            ChangedAt = at,
            Note = note
        };
        ValidateHistory(entry);
        _db.TaskStatusHistory.Add(entry);
    }

    private static string? ValidateManualMove(
        SimulationTaskEntity task,
        string toStatus,
        string? requestedSubStatus,
        bool clearSubStatus,
        bool hasWorkspaceWork)
    {
        var fromStatus = task.Status;

        if (fromStatus == SimulationTaskStatus.Done && toStatus != SimulationTaskStatus.Done)
        {
            throw new TaskBoardConflictException(
                "Completed tickets cannot be reopened.",
                "already_completed",
                fromStatus,
                task.SubStatus,
                []);
        }

        if (toStatus == SimulationTaskStatus.Done && fromStatus != SimulationTaskStatus.Done)
        {
            IReadOnlyList<string> allowed = fromStatus switch
            {
                SimulationTaskStatus.Todo => [SimulationTaskStatus.InProgress],
                SimulationTaskStatus.InProgress => [SimulationTaskStatus.Todo, SimulationTaskStatus.InReview],
                SimulationTaskStatus.InReview => [SimulationTaskStatus.InProgress],
                _ => []
            };
            throw new TaskBoardConflictException(
                "Tickets move to Done automatically once tests pass and your PR is merged.",
                "done_requires_merged_pr",
                fromStatus,
                task.SubStatus,
                allowed);
        }

        if (fromStatus == SimulationTaskStatus.Todo && toStatus == SimulationTaskStatus.InReview)
        {
            throw new TaskBoardConflictException(
                "Move this ticket to In Progress and save changes in the Workspace before requesting review.",
                "must_start_work_first",
                fromStatus,
                task.SubStatus,
                [SimulationTaskStatus.InProgress]);
        }

        if (fromStatus == SimulationTaskStatus.InReview && toStatus == SimulationTaskStatus.Todo)
        {
            throw new TaskBoardConflictException(
                "Move this ticket back to In Progress before returning it to To Do.",
                "invalid_transition",
                fromStatus,
                task.SubStatus,
                [SimulationTaskStatus.InProgress]);
        }

        if (requestedSubStatus == SimulationTaskSubStatus.ChangesRequested
            && task.SubStatus != SimulationTaskSubStatus.ChangesRequested)
        {
            throw new TaskBoardConflictException(
                "Changes Requested is set automatically by pull request reviews.",
                "changes_requested_pr_only",
                fromStatus,
                task.SubStatus,
                []);
        }

        if (task.SubStatus == SimulationTaskSubStatus.ChangesRequested
            && fromStatus != toStatus)
        {
            throw new TaskBoardConflictException(
                "Push an updated revision or PR to clear Changes Requested.",
                "changes_requested_requires_resubmission",
                fromStatus,
                task.SubStatus,
                []);
        }

        if (fromStatus == SimulationTaskStatus.InProgress && toStatus == SimulationTaskStatus.InReview)
        {
            if (!hasWorkspaceWork)
            {
                throw new TaskBoardConflictException(
                    "Save code changes or submit an attempt in the Workspace before moving to In Review.",
                    "no_workspace_work",
                    fromStatus,
                    task.SubStatus,
                    [SimulationTaskStatus.Todo]);
            }
            return null;
        }

        if (fromStatus != toStatus)
        {
            return toStatus == SimulationTaskStatus.InProgress ? requestedSubStatus : null;
        }

        if (toStatus != SimulationTaskStatus.InProgress)
        {
            return null;
        }

        if (!clearSubStatus && requestedSubStatus is null)
        {
            return task.SubStatus;
        }

        var nextSubStatus = clearSubStatus ? null : requestedSubStatus;
        if (task.SubStatus == SimulationTaskSubStatus.ChangesRequested
            && nextSubStatus != SimulationTaskSubStatus.ChangesRequested)
        {
            throw new TaskBoardConflictException(
                "Push an updated revision or PR to clear Changes Requested.",
                "changes_requested_requires_resubmission",
                fromStatus,
                task.SubStatus,
                []);
        }

        return nextSubStatus;
    }

    private static string BuildUpdateMessage(
        string taskKey,
        string toStatus,
        string? subStatus,
        bool statusChanged,
        bool subStatusChanged)
    {
        if (statusChanged)
        {
            return $"{taskKey} moved to {SimulationTaskStatus.FormatLabel(toStatus)}.";
        }

        if (subStatusChanged)
        {
            return subStatus == SimulationTaskSubStatus.Blocked
                ? $"{taskKey} flagged as Blocked."
                : $"{taskKey} blocker cleared.";
        }

        return $"{taskKey} is already in {SimulationTaskStatus.FormatLabel(toStatus)}.";
    }

    private static string FormatHistoryTitle(TaskStatusHistoryEntity h)
    {
        if (h.FromStatus is null)
        {
            return $"Assigned to {SimulationTaskStatus.FormatLabel(h.ToStatus)}";
        }

        if (!string.Equals(h.FromStatus, h.ToStatus, StringComparison.Ordinal))
        {
            return $"{SimulationTaskStatus.FormatLabel(h.FromStatus)} to {SimulationTaskStatus.FormatLabel(h.ToStatus)}";
        }

        if (h.SubStatus == SimulationTaskSubStatus.Blocked)
        {
            return "Flagged as Blocked";
        }

        if (h.SubStatus == SimulationTaskSubStatus.ChangesRequested)
        {
            return "Changes Requested";
        }

        return "Status updated";
    }

    public static void ValidateTask(SimulationTaskEntity task)
    {
        if (!SimulationTaskStatus.TryNormalize(task.Status, out _))
        {
            throw new TaskBoardValidationException($"Invalid task status '{task.Status}'.");
        }

        if (!SimulationTaskSubStatus.IsValid(task.SubStatus))
        {
            throw new TaskBoardValidationException($"Invalid task sub-status '{task.SubStatus}'.");
        }

        if (task.SubStatus is not null && task.Status != SimulationTaskStatus.InProgress)
        {
            throw new TaskBoardValidationException("Sub-status can only be set when task status is 'in_progress'.");
        }

        if (!SimulationTaskOwnerKind.IsValid(task.OwnerKind))
        {
            throw new TaskBoardValidationException($"Invalid task owner kind '{task.OwnerKind}'.");
        }

        var shouldBeEligible = task.OwnerKind != SimulationTaskOwnerKind.Teammate;
        if (task.IsLearnerEligible != shouldBeEligible)
        {
            throw new TaskBoardValidationException(
                $"Task learner eligibility ({task.IsLearnerEligible}) does not match owner kind '{task.OwnerKind}'.");
        }
    }

    public static void ValidateHistory(TaskStatusHistoryEntity history)
    {
        if (history.FromStatus is not null && !SimulationTaskStatus.TryNormalize(history.FromStatus, out _))
        {
            throw new TaskBoardValidationException($"Invalid history from-status '{history.FromStatus}'.");
        }

        if (!SimulationTaskStatus.TryNormalize(history.ToStatus, out _))
        {
            throw new TaskBoardValidationException($"Invalid history to-status '{history.ToStatus}'.");
        }

        if (!SimulationTaskSubStatus.IsValid(history.SubStatus))
        {
            throw new TaskBoardValidationException($"Invalid history sub-status '{history.SubStatus}'.");
        }

        if (!TaskChangeSource.IsValid(history.ChangeSource))
        {
            throw new TaskBoardValidationException($"Invalid history change source '{history.ChangeSource}'.");
        }
    }

    private static TaskBoardProgressDto ComputeProgressFromStatuses(IReadOnlyList<string> statuses)
    {
        var total = statuses.Count;
        var todo = statuses.Count(s => s == SimulationTaskStatus.Todo);
        var inProgress = statuses.Count(s => s == SimulationTaskStatus.InProgress);
        var inReview = statuses.Count(s => s == SimulationTaskStatus.InReview);
        var done = statuses.Count(s => s == SimulationTaskStatus.Done);
        var pct = total == 0 ? 0 : (int)Math.Round((done / (double)total) * 100);

        return new TaskBoardProgressDto(total, todo, inProgress, inReview, done, pct);
    }

    private static SimulationTaskDto MapTask(
        SimulationTaskEntity entity,
        IReadOnlyList<TaskStatusHistoryItemDto> history)
    {
        IReadOnlyList<string> criteria = [];
        try
        {
            var parsed = JsonSerializer.Deserialize<List<string>>(entity.AcceptanceCriteria, JsonOptions);
            if (parsed is not null)
            {
                criteria = parsed;
            }
        }
        catch (JsonException)
        {
            criteria = [];
        }

        return new SimulationTaskDto(
            entity.Id,
            entity.EnrollmentId,
            entity.RequirementId,
            entity.TaskKey,
            entity.Title,
            entity.Description,
            criteria,
            entity.Status,
            entity.SortOrder,
            entity.DueAt,
            entity.AssignedAt,
            entity.StatusChangedAt,
            entity.CompletedAt,
            history,
            entity.SubStatus,
            entity.OwnerKind,
            entity.IsLearnerEligible,
            entity.AssigneePersonaId,
            entity.AssigneeName,
            entity.AssigneeTitle,
            entity.AssigneeInitials);
    }

    private static TaskStatusHistoryItemDto MapHistory(TaskStatusHistoryEntity entity) =>
        new(
            entity.Id,
            entity.FromStatus,
            entity.ToStatus,
            entity.ChangedAt,
            entity.Note,
            entity.SubStatus,
            entity.ChangeSource,
            entity.ActorName,
            entity.ActorRole);

    private async Task<ScenarioEntity?> FindPublishedScenarioAsync(string idOrCode, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idOrCode))
        {
            return null;
        }

        var trimmed = idOrCode.Trim();
        if (Guid.TryParse(trimmed, out var id))
        {
            return await _db.Scenarios
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.IsPublished && s.Id == id, ct);
        }

        var normalizedCode = trimmed.ToUpperInvariant();
        return await _db.Scenarios
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.IsPublished && s.Code.ToUpper() == normalizedCode, ct);
    }

    private static ParsedSpecification ParseProjectBrief(string rawJson)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(rawJson) ? "{}" : rawJson);
            return SpecificationHelper.Parse(doc.RootElement);
        }
        catch (JsonException)
        {
            return new ParsedSpecification(string.Empty, [], []);
        }
    }

    private static string ExtractTicketId(string teamContextJson, string fallbackCode)
    {
        try
        {
            using var doc = JsonDocument.Parse(string.IsNullOrWhiteSpace(teamContextJson) ? "{}" : teamContextJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("ticketId", out var prop)
                && prop.ValueKind == JsonValueKind.String)
            {
                var ticket = prop.GetString()?.Trim();
                if (!string.IsNullOrWhiteSpace(ticket))
                {
                    return ticket;
                }
            }
        }
        catch (JsonException)
        {
            // Fallback below.
        }

        return string.IsNullOrWhiteSpace(fallbackCode) ? "TASK" : fallbackCode.Trim();
    }

    private static ScenarioSummaryDto MapScenarioSummary(
        ScenarioEntity entity,
        SimulationEnrollmentEntity enrollment)
    {
        var company = DeserializeOrDefault(
            entity.CompanyContext,
            new ScenarioCompanyContextDto(string.Empty, string.Empty, string.Empty, string.Empty));
        var team = DeserializeOrDefault(
            entity.TeamContext,
            new ScenarioTeamContextDto(string.Empty, string.Empty, string.Empty, string.Empty));
        var overview = ParseProjectBrief(entity.ProjectBrief).Overview;

        return new ScenarioSummaryDto(
            entity.Id,
            entity.Code,
            entity.Title,
            entity.RoleTrack,
            entity.DifficultyLevel.ToDbString(),
            entity.SourceType.ToDbString(),
            entity.XpReward,
            entity.EstimatedMinutes,
            entity.RequiredSkills,
            company,
            team,
            overview,
            EnrollmentService.MapSummary(enrollment));
    }

    private static T DeserializeOrDefault<T>(string rawJson, T fallback)
    {
        try
        {
            return JsonSerializer.Deserialize<T>(string.IsNullOrWhiteSpace(rawJson) ? "{}" : rawJson, JsonOptions) ?? fallback;
        }
        catch (JsonException)
        {
            return fallback;
        }
    }
}
