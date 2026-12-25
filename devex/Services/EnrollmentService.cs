using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace devex.Services;

/// <summary>
/// Manages learner simulation enrollment lifecycle states: active, paused, and resumed (FR-07).
/// </summary>
public sealed class EnrollmentService : IEnrollmentService
{
    private readonly AppDbContext _db;
    private readonly TeamFeedService _teamFeed;
    private readonly SimulationTaskService _taskService;

    public EnrollmentService(AppDbContext db, TeamFeedService teamFeed, SimulationTaskService taskService)
    {
        _db = db;
        _teamFeed = teamFeed;
        _taskService = taskService;
    }

    public static bool TryParseStatusFilter(string? value, out EnrollmentStatus? parsed)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            parsed = null;
            return true;
        }

        switch (value.Trim().ToLowerInvariant())
        {
            case "active":
                parsed = EnrollmentStatus.Active;
                return true;
            case "paused":
                parsed = EnrollmentStatus.Paused;
                return true;
            case "completed":
                parsed = EnrollmentStatus.Completed;
                return true;
            case "dropped":
                parsed = EnrollmentStatus.Dropped;
                return true;
            default:
                parsed = null;
                return false;
        }
    }

    public async Task<EnrollmentListResponse> ListForUserAsync(
        Guid userId,
        EnrollmentStatus? statusFilter = null,
        CancellationToken ct = default)
    {
        var all = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .Where(e => e.UserId == userId)
            .OrderByDescending(e => e.UpdatedAt)
            .ToListAsync(ct);

        var activeCount = all.Count(e => e.Status == EnrollmentStatus.Active);
        var pausedCount = all.Count(e => e.Status == EnrollmentStatus.Paused);
        var completedCount = all.Count(e => e.Status == EnrollmentStatus.Completed);
        var droppedCount = all.Count(e => e.Status == EnrollmentStatus.Dropped);

        IEnumerable<SimulationEnrollmentEntity> filtered = all;
        if (statusFilter.HasValue)
        {
            filtered = filtered.Where(e => e.Status == statusFilter.Value);
        }

        var items = filtered
            .Where(e => e.Scenario is not null)
            .Select(MapDetail)
            .ToList();

        return new EnrollmentListResponse(
            items,
            activeCount,
            pausedCount,
            completedCount,
            droppedCount,
            all.Count);
    }

    public async Task<Dictionary<Guid, ScenarioEnrollmentSummaryDto>> GetUserEnrollmentMapAsync(
        Guid userId,
        CancellationToken ct = default)
    {
        var entities = await _db.SimulationEnrollments
            .AsNoTracking()
            .Where(e => e.UserId == userId)
            .ToListAsync(ct);

        return entities.ToDictionary(e => e.ScenarioId, MapSummary);
    }

    public async Task<EnrollmentDetailDto?> GetForUserAsync(
        Guid userId,
        string idOrCode,
        CancellationToken ct = default)
    {
        var entity = await FindUserEnrollmentAsync(userId, idOrCode, asNoTracking: true, ct);
        return entity is null || entity.Scenario is null ? null : MapDetail(entity);
    }

    public async Task<EnrollmentActionResult> EnrollAndStartAsync(
        Guid userId,
        string scenarioIdOrCode,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scenarioIdOrCode))
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status400BadRequest,
                Error: "A scenarioId or scenarioCode is required to enroll.");
        }

        var scenario = await FindPublishedScenarioAsync(scenarioIdOrCode, ct);
        if (scenario is null)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status404NotFound,
                Error: "Scenario not found.");
        }

        var existing = await _db.SimulationEnrollments
            .Include(e => e.Scenario)
            .FirstOrDefaultAsync(e => e.UserId == userId && e.ScenarioId == scenario.Id, ct);

        var now = DateTimeOffset.UtcNow;

        if (existing is not null)
        {
            if (existing.Status == EnrollmentStatus.Dropped)
            {
                existing.Status = EnrollmentStatus.Active;
                existing.StartedAt = now;
                existing.PausedAt = null;
                existing.ResumedAt = null;
                existing.CompletedAt = null;
                existing.DroppedAt = null;
                existing.ElapsedSeconds = 0;
                existing.PauseCount = 0;
                existing.UpdatedAt = now;

                await _db.SaveChangesAsync(ct);
                var existingPrs = await _db.SimulatedPullRequests
                    .Where(p => p.UserId == userId && p.ScenarioId == scenario.Id)
                    .ToListAsync(ct);
                if (existingPrs.Count > 0)
                {
                    if (_db.Database.IsRelational())
                    {
                        await _db.SimulatedPullRequests
                            .Where(p => p.UserId == userId && p.ScenarioId == scenario.Id)
                            .ExecuteDeleteAsync(ct);
                    }
                    else
                    {
                        _db.SimulatedPullRequests.RemoveRange(existingPrs);
                        await _db.SaveChangesAsync(ct);
                    }
                }
                await _taskService.EnsureTasksAssignedAsync(userId, existing, scenario, resetExisting: true, ct);
                await _teamFeed.TryTriggerEnrolledAsync(userId, existing, scenario, clearPriorRun: false, ct);

                return new EnrollmentActionResult(
                    Ok: true,
                    StatusCode: StatusCodes.Status201Created,
                    Message: $"Re-enrolled in {scenario.Title}. Simulation is now active.",
                    Enrollment: MapDetail(existing));
            }

            var conflictMessage = existing.Status switch
            {
                EnrollmentStatus.Paused => "You are already enrolled in this scenario (currently paused). Resume it to continue.",
                EnrollmentStatus.Completed => "You have already completed this scenario.",
                _ => "You are already enrolled and active in this scenario."
            };

            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: conflictMessage,
                Enrollment: MapDetail(existing));
        }

        var entity = new SimulationEnrollmentEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ScenarioId = scenario.Id,
            Status = EnrollmentStatus.Active,
            StartedAt = now,
            PausedAt = null,
            ResumedAt = null,
            CompletedAt = null,
            DroppedAt = null,
            ElapsedSeconds = 0,
            PauseCount = 0,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.SimulationEnrollments.Add(entity);

        try
        {
            await _db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _db.Entry(entity).State = EntityState.Detached;
            var raced = await _db.SimulationEnrollments
                .AsNoTracking()
                .Include(e => e.Scenario)
                .FirstOrDefaultAsync(e => e.UserId == userId && e.ScenarioId == scenario.Id, ct);

            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: "You are already enrolled in this scenario.",
                Enrollment: raced is null ? null : MapDetail(raced));
        }

        entity.Scenario = scenario;
        await _taskService.EnsureTasksAssignedAsync(userId, entity, scenario, resetExisting: false, ct);
        await _teamFeed.TryTriggerEnrolledAsync(userId, entity, scenario, clearPriorRun: false, ct);

        return new EnrollmentActionResult(
            Ok: true,
            StatusCode: StatusCodes.Status201Created,
            Message: $"Enrolled in {scenario.Title}. Simulation is now active.",
            Enrollment: MapDetail(entity));
    }

    public async Task<EnrollmentActionResult> PauseAsync(
        Guid userId,
        string idOrCode,
        CancellationToken ct = default)
    {
        var entity = await FindUserEnrollmentAsync(userId, idOrCode, asNoTracking: false, ct);
        if (entity is null || entity.Scenario is null)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status404NotFound,
                Error: "Enrollment not found.");
        }

        if (entity.Status == EnrollmentStatus.Paused)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: "Simulation is already paused.",
                Enrollment: MapDetail(entity));
        }

        if (entity.Status == EnrollmentStatus.Completed)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: "Completed simulations cannot be paused.",
                Enrollment: MapDetail(entity));
        }

        if (entity.Status == EnrollmentStatus.Dropped)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: "Dropped simulations cannot be paused. Enroll again to restart.",
                Enrollment: MapDetail(entity));
        }

        var now = DateTimeOffset.UtcNow;
        var activeSince = entity.ResumedAt ?? entity.StartedAt;
        var deltaSeconds = (int)Math.Max(0, Math.Floor((now - activeSince).TotalSeconds));

        entity.ElapsedSeconds += deltaSeconds;
        entity.Status = EnrollmentStatus.Paused;
        entity.PausedAt = now;
        entity.PauseCount += 1;
        entity.UpdatedAt = now;

        await _db.SaveChangesAsync(ct);
        await _teamFeed.TryTriggerPausedAsync(userId, entity, entity.Scenario, ct);

        return new EnrollmentActionResult(
            Ok: true,
            StatusCode: StatusCodes.Status200OK,
            Message: $"{entity.Scenario.Title} has been paused.",
            Enrollment: MapDetail(entity));
    }

    public async Task<EnrollmentActionResult> ResumeAsync(
        Guid userId,
        string idOrCode,
        CancellationToken ct = default)
    {
        var entity = await FindUserEnrollmentAsync(userId, idOrCode, asNoTracking: false, ct);
        if (entity is null || entity.Scenario is null)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status404NotFound,
                Error: "Enrollment not found.");
        }

        if (entity.Status == EnrollmentStatus.Active)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: "Simulation is already active.",
                Enrollment: MapDetail(entity));
        }

        if (entity.Status == EnrollmentStatus.Completed)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: "Completed simulations cannot be resumed.",
                Enrollment: MapDetail(entity));
        }

        if (entity.Status == EnrollmentStatus.Dropped)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: "Dropped simulations cannot be resumed. Enroll again to restart.",
                Enrollment: MapDetail(entity));
        }

        var now = DateTimeOffset.UtcNow;
        entity.Status = EnrollmentStatus.Active;
        entity.ResumedAt = now;
        entity.PausedAt = null;
        entity.UpdatedAt = now;

        await _db.SaveChangesAsync(ct);
        await _teamFeed.TryTriggerResumedAsync(userId, entity, entity.Scenario, ct);

        return new EnrollmentActionResult(
            Ok: true,
            StatusCode: StatusCodes.Status200OK,
            Message: $"{entity.Scenario.Title} has been resumed.",
            Enrollment: MapDetail(entity));
    }

    public async Task<EnrollmentActionResult> DropAsync(
        Guid userId,
        string idOrCode,
        CancellationToken ct = default)
    {
        var entity = await FindUserEnrollmentAsync(userId, idOrCode, asNoTracking: false, ct);
        if (entity is null || entity.Scenario is null)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status404NotFound,
                Error: "Enrollment not found.");
        }

        if (entity.Status == EnrollmentStatus.Dropped)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: "Simulation is already dropped.",
                Enrollment: MapDetail(entity));
        }

        if (entity.Status == EnrollmentStatus.Completed)
        {
            return new EnrollmentActionResult(
                Ok: false,
                StatusCode: StatusCodes.Status409Conflict,
                Error: "Completed simulations cannot be dropped.",
                Enrollment: MapDetail(entity));
        }

        var now = DateTimeOffset.UtcNow;
        if (entity.Status == EnrollmentStatus.Active)
        {
            var activeSince = entity.ResumedAt ?? entity.StartedAt;
            var deltaSeconds = (int)Math.Max(0, Math.Floor((now - activeSince).TotalSeconds));
            entity.ElapsedSeconds += deltaSeconds;
        }

        entity.Status = EnrollmentStatus.Dropped;
        entity.DroppedAt = now;
        entity.PausedAt = null;
        entity.UpdatedAt = now;

        await _db.SaveChangesAsync(ct);

        return new EnrollmentActionResult(
            Ok: true,
            StatusCode: StatusCodes.Status200OK,
            Message: $"{entity.Scenario.Title} has been dropped.",
            Enrollment: MapDetail(entity));
    }

    public static ScenarioEnrollmentSummaryDto MapSummary(SimulationEnrollmentEntity entity) =>
        new(
            entity.Id,
            entity.Status.ToDbString(),
            entity.StartedAt,
            entity.PausedAt,
            entity.ResumedAt,
            entity.CompletedAt,
            entity.DroppedAt,
            entity.ElapsedSeconds,
            entity.PauseCount,
            entity.UpdatedAt);

    private static EnrollmentDetailDto MapDetail(SimulationEnrollmentEntity entity)
    {
        var scenario = entity.Scenario!;
        return new EnrollmentDetailDto(
            entity.Id,
            entity.UserId,
            entity.ScenarioId,
            scenario.Code,
            scenario.Title,
            scenario.RoleTrack,
            scenario.DifficultyLevel.ToDbString(),
            scenario.XpReward,
            scenario.EstimatedMinutes,
            entity.Status.ToDbString(),
            entity.StartedAt,
            entity.PausedAt,
            entity.ResumedAt,
            entity.CompletedAt,
            entity.DroppedAt,
            entity.ElapsedSeconds,
            entity.PauseCount,
            entity.CreatedAt,
            entity.UpdatedAt);
    }

    private async Task<ScenarioEntity?> FindPublishedScenarioAsync(string idOrCode, CancellationToken ct)
    {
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

    private async Task<SimulationEnrollmentEntity?> FindUserEnrollmentAsync(
        Guid userId,
        string idOrCode,
        bool asNoTracking,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(idOrCode))
        {
            return null;
        }

        var trimmed = idOrCode.Trim();
        IQueryable<SimulationEnrollmentEntity> query = _db.SimulationEnrollments
            .Include(e => e.Scenario)
            .Where(e => e.UserId == userId);

        if (asNoTracking)
        {
            query = query.AsNoTracking();
        }

        if (Guid.TryParse(trimmed, out var guid))
        {
            return await query.FirstOrDefaultAsync(e => e.Id == guid || e.ScenarioId == guid, ct);
        }

        var normalizedCode = trimmed.ToUpperInvariant();
        return await query.FirstOrDefaultAsync(
            e => e.Scenario != null && e.Scenario.Code.ToUpper() == normalizedCode,
            ct);
    }
}
