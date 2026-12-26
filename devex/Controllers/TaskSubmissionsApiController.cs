using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Per-user, per-scenario task submission evaluation, revision/resubmission (FR-28),
/// and historical submission &amp; feedback persistence endpoints (FR-29).
/// </summary>
[ApiController]
[Route("api/workspace/{idOrCode}/submissions")]
[RequireAuth(UserRoles.Learner)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class TaskSubmissionsApiController : DevExApiControllerBase
{
    private readonly TaskSubmissionService _submissionService;
    private readonly ILogger<TaskSubmissionsApiController> _logger;

    public TaskSubmissionsApiController(
        TaskSubmissionService submissionService,
        ILogger<TaskSubmissionsApiController> logger)
    {
        _submissionService = submissionService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> ListHistory(string idOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var history = await _submissionService.GetHistoryAsync(userId, idOrCode, ct);
            if (history is null)
            {
                return NotFound(new { error = "Scenario not found." });
            }

            return Ok(history);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load submission history for {Scenario} and user {UserId}.", idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load submission history." });
        }
    }

    [HttpGet("{submissionId:guid}")]
    public async Task<IActionResult> GetDetail(string idOrCode, Guid submissionId, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var detail = await _submissionService.GetSubmissionDetailAsync(userId, idOrCode, submissionId, ct);
            if (detail is null)
            {
                return NotFound(new { error = "Submission attempt not found." });
            }

            return Ok(detail);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load submission {SubmissionId} for {Scenario} and user {UserId}.",
                submissionId, idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load submission details." });
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(262_144)]
    public async Task<IActionResult> Submit(
        string idOrCode,
        [FromBody] SubmitTaskRequest? request,
        CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var result = await _submissionService.SubmitAsync(userId, idOrCode, request, ct);
            return StatusCode(StatusCodes.Status201Created, result);
        }
        catch (SubmissionScenarioNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (SubmissionPayloadTooLargeException ex)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = ex.Message });
        }
        catch (SubmissionValidationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (SubmissionConflictException ex)
        {
            return Conflict(new { error = ex.Message, reasonCode = ex.ReasonCode });
        }
        catch (InvalidCodeSubmissionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (ExecutionQueueFullException ex)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = ex.Message });
        }
        catch (ExecutionBackendUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to evaluate submission for {Scenario} and user {UserId}.", idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to evaluate task submission." });
        }
    }

    [HttpPost("{submissionId:guid}/restore")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Restore(string idOrCode, Guid submissionId, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var result = await _submissionService.RestoreSubmissionAsync(userId, idOrCode, submissionId, ct);
            return Ok(result);
        }
        catch (SubmissionScenarioNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (SubmissionNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (SubmissionValidationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (SubmissionConflictException ex)
        {
            return Conflict(new { error = ex.Message, reasonCode = ex.ReasonCode });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to restore submission {SubmissionId} for {Scenario} and user {UserId}.",
                submissionId, idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to restore submission code." });
        }
    }
}
