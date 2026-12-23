using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Authenticated REST API for learner progress aggregation (FR-32)
/// and completed simulation result drill-down inspection (FR-33).
/// </summary>
[ApiController]
[Route("api/dashboard")]
[RequireAuth(UserRoles.Learner)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class LearnerProgressApiController : ControllerBase
{
    private readonly LearnerProgressService _progressService;
    private readonly ILogger<LearnerProgressApiController> _logger;

    public LearnerProgressApiController(
        LearnerProgressService progressService,
        ILogger<LearnerProgressApiController> logger)
    {
        _progressService = progressService;
        _logger = logger;
    }

    private static bool TryGetUserGuid(HttpContext httpContext, out Guid userId)
    {
        var raw = httpContext.GetDevExAuth()?.User.Id;
        return Guid.TryParse(raw, out userId);
    }

    /// <summary>
    /// GET /api/dashboard/progress
    /// FR-32: Returns aggregated completed/in-progress simulation summaries and overall learner results.
    /// </summary>
    [HttpGet("progress")]
    public async Task<IActionResult> GetProgress(CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var progress = await _progressService.GetDashboardProgressAsync(userId, ct);
            return Ok(progress);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to aggregate learner progress for user {UserId}.", userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load learner progress." });
        }
    }

    /// <summary>
    /// GET /api/dashboard/results/{code}?attemptId={guid?}
    /// FR-33: Returns past task results, feedback, code snapshot, and PR review summary for a completed simulation.
    /// </summary>
    [HttpGet("results/{code}")]
    public async Task<IActionResult> GetCompletedResult(
        string code,
        [FromQuery] Guid? attemptId,
        CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var lookup = await _progressService.GetCompletedSimulationResultAsync(userId, code, attemptId, ct);
            return lookup.Status switch
            {
                CompletedResultLookupStatus.Found => Ok(lookup.Result),
                CompletedResultLookupStatus.NotCompleted => Conflict(new
                {
                    error = "Simulation has not been completed yet. Complete and merge its pull request to review final results.",
                    scenarioCode = lookup.ScenarioCode
                }),
                _ => NotFound(new { error = "Completed simulation result not found." })
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load completed result for scenario {ScenarioCode} and user {UserId}.", code, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load simulation results." });
        }
    }

    /// <summary>
    /// GET /api/dashboard/results/{code}/attempts/{submissionId}
    /// FR-33: Fetches full evaluation breakdown and code snapshot for a specific historical submission attempt.
    /// </summary>
    [HttpGet("results/{code}/attempts/{submissionId:guid}")]
    public async Task<IActionResult> GetAttemptDetail(
        string code,
        Guid submissionId,
        CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var detail = await _progressService.GetCompletedAttemptDetailAsync(userId, code, submissionId, ct);
            if (detail is null)
            {
                return NotFound(new { error = "Submission attempt not found for this completed simulation." });
            }

            return Ok(detail);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load attempt {SubmissionId} for scenario {ScenarioCode} and user {UserId}.",
                submissionId, code, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load attempt details." });
        }
    }
}
