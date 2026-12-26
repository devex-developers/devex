using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

[ApiController]
[Route("api/simulations/{scenarioIdOrCode}/tasks")]
[RequireAuth(UserRoles.Learner)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class SimulationTasksApiController : DevExApiControllerBase
{
    private readonly SimulationTaskService _taskService;
    private readonly TeamFeedService _teamFeed;
    private readonly ILogger<SimulationTasksApiController> _logger;

    public SimulationTasksApiController(
        SimulationTaskService taskService,
        TeamFeedService teamFeed,
        ILogger<SimulationTasksApiController> logger)
    {
        _taskService = taskService;
        _teamFeed = teamFeed;
        _logger = logger;
    }

    /// <summary>
    /// GET /api/simulations/{scenarioIdOrCode}/tasks
    /// Returns assigned tasks grouped for the Kanban board along with progress metrics and status history.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> GetBoard(string scenarioIdOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var board = await _taskService.GetBoardAsync(userId, scenarioIdOrCode, ct);
            if (board is null)
            {
                return NotFound(new { error = "Active enrollment not found for this scenario." });
            }

            return Ok(board);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load task board for scenario {Scenario}.", scenarioIdOrCode);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load task board." });
        }
    }

    /// <summary>
    /// PATCH /api/simulations/{scenarioIdOrCode}/tasks/{taskId}/status
    /// Updates a task's status (FR-20) and records the exact timestamp in task_status_history (FR-22).
    /// </summary>
    [HttpPatch("{taskId:guid}/status")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateStatus(
        string scenarioIdOrCode,
        Guid taskId,
        [FromBody] UpdateTaskStatusRequest? request,
        CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Status))
        {
            return BadRequest(new { error = "A target status is required." });
        }

        try
        {
            var result = await _taskService.UpdateStatusAsync(
                userId,
                scenarioIdOrCode,
                taskId,
                request.Status,
                request.Note,
                request.SubStatus,
                request.ClearSubStatus,
                ct);

            if (result.AutoResumed)
            {
                var teamUpdate = await _teamFeed.TryTriggerResumedForScenarioAsync(userId, scenarioIdOrCode, ct);
                if (teamUpdate is not null)
                {
                    result = result with { TeamUpdate = teamUpdate };
                }
            }

            return Ok(result);
        }
        catch (TaskBoardValidationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (TaskBoardNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (TaskBoardConflictException ex)
        {
            return Conflict(new
            {
                error = ex.Message,
                reasonCode = ex.ReasonCode,
                currentStatus = ex.CurrentStatus,
                subStatus = ex.SubStatus,
                allowedStatuses = ex.AllowedStatuses
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update task {TaskId} status in scenario {Scenario}.", taskId, scenarioIdOrCode);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to update task status." });
        }
    }

    /// <summary>
    /// POST /api/simulations/{scenarioIdOrCode}/tasks/{taskId}/claim
    /// Claims an unassigned ticket for the learner.
    /// </summary>
    [HttpPost("{taskId:guid}/claim")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ClaimTask(string scenarioIdOrCode, Guid taskId, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var result = await _taskService.ClaimTaskAsync(userId, scenarioIdOrCode, taskId, ct);
            if (result.AutoResumed)
            {
                var teamUpdate = await _teamFeed.TryTriggerResumedForScenarioAsync(userId, scenarioIdOrCode, ct);
                if (teamUpdate is not null)
                {
                    result = result with { TeamUpdate = teamUpdate };
                }
            }
            return Ok(result);
        }
        catch (TaskBoardNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (TaskBoardConflictException ex)
        {
            return Conflict(new
            {
                error = ex.Message,
                reasonCode = ex.ReasonCode,
                currentStatus = ex.CurrentStatus,
                subStatus = ex.SubStatus,
                allowedStatuses = ex.AllowedStatuses
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to claim task {TaskId} in scenario {Scenario}.", taskId, scenarioIdOrCode);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to claim ticket." });
        }
    }

    /// <summary>
    /// POST /api/simulations/{scenarioIdOrCode}/tasks/{taskId}/unassign
    /// Returns a learner-owned To Do ticket back to the unassigned backlog.
    /// </summary>
    [HttpPost("{taskId:guid}/unassign")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UnassignTask(string scenarioIdOrCode, Guid taskId, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var result = await _taskService.UnassignTaskAsync(userId, scenarioIdOrCode, taskId, ct);
            if (result.AutoResumed)
            {
                var teamUpdate = await _teamFeed.TryTriggerResumedForScenarioAsync(userId, scenarioIdOrCode, ct);
                if (teamUpdate is not null)
                {
                    result = result with { TeamUpdate = teamUpdate };
                }
            }
            return Ok(result);
        }
        catch (TaskBoardNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (TaskBoardConflictException ex)
        {
            return Conflict(new
            {
                error = ex.Message,
                reasonCode = ex.ReasonCode,
                currentStatus = ex.CurrentStatus,
                subStatus = ex.SubStatus,
                allowedStatuses = ex.AllowedStatuses
            });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to unassign task {TaskId} in scenario {Scenario}.", taskId, scenarioIdOrCode);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to unassign ticket." });
        }
    }

    /// <summary>
    /// GET /api/simulations/{scenarioIdOrCode}/tasks/{taskId}/history
    /// Returns timestamped status change history for a single task (FR-22).
    /// </summary>
    [HttpGet("{taskId:guid}/history")]
    public async Task<IActionResult> GetHistory(string scenarioIdOrCode, Guid taskId, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var history = await _taskService.GetTaskHistoryAsync(userId, scenarioIdOrCode, taskId, ct);
            if (history is null)
            {
                return NotFound(new { error = "Task not found." });
            }

            return Ok(new { taskId, history });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load status history for task {TaskId}.", taskId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load task status history." });
        }
    }

    /// <summary>
    /// GET /api/simulations/{scenarioIdOrCode}/tasks/{taskId}/timeline
    /// Returns a unified chronological activity timeline (status transitions, submissions, PR reviews, team mentions).
    /// </summary>
    [HttpGet("{taskId:guid}/timeline")]
    public async Task<IActionResult> GetTimeline(string scenarioIdOrCode, Guid taskId, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var timeline = await _taskService.GetTaskTimelineAsync(userId, scenarioIdOrCode, taskId, ct);
            if (timeline is null)
            {
                return NotFound(new { error = "Task not found." });
            }

            return Ok(new { taskId, timeline });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load activity timeline for task {TaskId}.", taskId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load task activity timeline." });
        }
    }
}
