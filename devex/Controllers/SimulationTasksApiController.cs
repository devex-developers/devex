using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

[ApiController]
[Route("api/simulations/{scenarioIdOrCode}/tasks")]
[RequireAuth]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class SimulationTasksApiController : ControllerBase
{
    private readonly SimulationTaskService _taskService;
    private readonly ILogger<SimulationTasksApiController> _logger;

    public SimulationTasksApiController(
        SimulationTaskService taskService,
        ILogger<SimulationTasksApiController> logger)
    {
        _taskService = taskService;
        _logger = logger;
    }

    private static bool TryGetUserGuid(HttpContext httpContext, out Guid userId)
    {
        var raw = httpContext.GetDevExAuth()?.User.Id;
        return Guid.TryParse(raw, out userId);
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
                ct);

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
            return Conflict(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to update task {TaskId} status in scenario {Scenario}.", taskId, scenarioIdOrCode);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to update task status." });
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
}
