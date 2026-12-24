using System.Text.Json;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace devex.Services;

public sealed class TaskBoardNotFoundException(string message) : Exception(message);
public sealed class TaskBoardValidationException(string message) : Exception(message);
public sealed class TaskBoardConflictException(string message) : Exception(message);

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
                SortOrder = i + 1,
                DueAt = baseStart.AddMinutes(deadlineMinutes),
                AssignedAt = baseStart,
                StatusChangedAt = isCompleted ? completedAt : now,
                CompletedAt = isCompleted ? completedAt : null,
                CreatedAt = now,
                UpdatedAt = now
            };

            _db.SimulationTasks.Add(taskEntity);
            addedTasks.Add(taskEntity);

            var initialHistory = new TaskStatusHistoryEntity
            {
                Id = Guid.NewGuid(),
                TaskId = taskId,
                UserId = userId,
                FromStatus = null,
                ToStatus = SimulationTaskStatus.Todo,
                ChangedAt = baseStart,
                Note = resetExisting ? "Re-assigned on scenario re-enrollment" : "Assigned on scenario enrollment"
            };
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
                    ChangedAt = completedAt,
                    Note = "Completed on pull request merge"
                };
                _db.TaskStatusHistory.Add(completionHistory);
                addedHistory.Add(completionHistory);
            }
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
        CancellationToken ct = default)
    {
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
            var previousStatus = task.Status;
            task.Status = SimulationTaskStatus.Done;
            task.StatusChangedAt = completedAt;
            task.CompletedAt = completedAt;
            task.UpdatedAt = now;

            _db.TaskStatusHistory.Add(new TaskStatusHistoryEntity
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                UserId = userId,
                FromStatus = previousStatus,
                ToStatus = SimulationTaskStatus.Done,
                ChangedAt = completedAt,
                Note = transitionNote
            });
        }

        await _db.SaveChangesAsync(ct);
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
            await MarkAllDoneForEnrollmentAsync(userId, enrollment, scenario, "Completed on pull request merge", ct);
        }
        else
        {
            var hasTasks = await _db.SimulationTasks
                .AsNoTracking()
                .AnyAsync(t => t.EnrollmentId == enrollment.Id, ct);

            if (!hasTasks)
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

        var progress = ComputeProgress(tasks);
        var scenarioSummary = MapScenarioSummary(scenario, enrollment);
        var enrollmentSummary = EnrollmentService.MapSummary(enrollment);

        return new TaskBoardResponse(scenarioSummary, enrollmentSummary, progress, taskDtos);
    }

    public async Task<TaskStatusUpdateResponse> UpdateStatusAsync(
        Guid userId,
        string scenarioIdOrCode,
        Guid taskId,
        string newStatus,
        string? note,
        CancellationToken ct = default)
    {
        if (!SimulationTaskStatus.TryNormalize(newStatus, out var normalizedStatus))
        {
            throw new TaskBoardValidationException(
                "Status must be one of: todo, in_progress, in_review, done.");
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
            .AsNoTracking()
            .FirstOrDefaultAsync(e => e.UserId == userId && e.ScenarioId == scenario.Id, ct);

        if (enrollment is null)
        {
            throw new TaskBoardNotFoundException("You are not enrolled in this scenario.");
        }

        if (enrollment.Status == EnrollmentStatus.Dropped)
        {
            throw new TaskBoardConflictException("Cannot update tasks for a dropped simulation.");
        }

        var task = await _db.SimulationTasks
            .FirstOrDefaultAsync(t => t.Id == taskId && t.EnrollmentId == enrollment.Id && t.UserId == userId, ct)
            ?? throw new TaskBoardNotFoundException("Task not found.");

        var previousStatus = task.Status;
        var changed = !string.Equals(previousStatus, normalizedStatus, StringComparison.Ordinal);

        if (changed)
        {
            var now = DateTimeOffset.UtcNow;
            task.Status = normalizedStatus;
            task.StatusChangedAt = now;
            task.CompletedAt = normalizedStatus == SimulationTaskStatus.Done ? now : null;
            task.UpdatedAt = now;

            _db.TaskStatusHistory.Add(new TaskStatusHistoryEntity
            {
                Id = Guid.NewGuid(),
                TaskId = task.Id,
                UserId = userId,
                FromStatus = previousStatus,
                ToStatus = normalizedStatus,
                ChangedAt = now,
                Note = trimmedNote
            });

            await _db.SaveChangesAsync(ct);
        }

        var allTasks = await _db.SimulationTasks
            .AsNoTracking()
            .Where(t => t.EnrollmentId == enrollment.Id)
            .ToListAsync(ct);

        var history = await _db.TaskStatusHistory
            .AsNoTracking()
            .Where(h => h.TaskId == task.Id)
            .OrderByDescending(h => h.ChangedAt)
            .Select(h => new TaskStatusHistoryItemDto(h.Id, h.FromStatus, h.ToStatus, h.ChangedAt, h.Note))
            .ToListAsync(ct);

        var progress = ComputeProgress(allTasks);
        var message = changed
            ? $"{task.TaskKey} moved to {SimulationTaskStatus.FormatLabel(normalizedStatus)}."
            : $"{task.TaskKey} is already in {SimulationTaskStatus.FormatLabel(normalizedStatus)}.";

        return new TaskStatusUpdateResponse(MapTask(task, history), progress, message);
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

        return await _db.TaskStatusHistory
            .AsNoTracking()
            .Where(h => h.TaskId == taskId)
            .OrderByDescending(h => h.ChangedAt)
            .Select(h => new TaskStatusHistoryItemDto(h.Id, h.FromStatus, h.ToStatus, h.ChangedAt, h.Note))
            .ToListAsync(ct);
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

        var statuses = await _db.SimulationTasks
            .AsNoTracking()
            .Where(t => t.EnrollmentId == enrollment.Id)
            .Select(t => t.Status)
            .ToListAsync(ct);

        if (statuses.Count == 0 || (enrollment.Status == EnrollmentStatus.Completed && statuses.Any(s => s != SimulationTaskStatus.Done)))
        {
            var scenario = await _db.Scenarios
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == scenarioId, ct);

            if (scenario is not null)
            {
                if (enrollment.Status == EnrollmentStatus.Completed)
                {
                    await MarkAllDoneForEnrollmentAsync(userId, enrollment, scenario, "Completed on pull request merge", ct);
                }
                else
                {
                    await EnsureTasksAssignedAsync(userId, enrollment, scenario, resetExisting: false, ct);
                }

                statuses = await _db.SimulationTasks
                    .AsNoTracking()
                    .Where(t => t.EnrollmentId == enrollment.Id)
                    .Select(t => t.Status)
                    .ToListAsync(ct);
            }
        }

        return ComputeProgressFromStatuses(statuses);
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
        ComputeProgressFromStatuses(tasks.Select(t => t.Status).ToList());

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
            history);
    }

    private static TaskStatusHistoryItemDto MapHistory(TaskStatusHistoryEntity entity) =>
        new(entity.Id, entity.FromStatus, entity.ToStatus, entity.ChangedAt, entity.Note);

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
