using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

[ApiController]
[Route("api/workspace/{idOrCode}/pull-request")]
[RequireAuth(UserRoles.Learner)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class PullRequestsApiController : ControllerBase
{
    private readonly PullRequestService _prService;
    private readonly ILogger<PullRequestsApiController> _logger;

    public PullRequestsApiController(
        PullRequestService prService,
        ILogger<PullRequestsApiController> logger)
    {
        _prService = prService;
        _logger = logger;
    }

    private static bool TryGetUserGuid(HttpContext httpContext, out Guid userId)
    {
        var raw = httpContext.GetDevExAuth()?.User.Id;
        return Guid.TryParse(raw, out userId);
    }

    [HttpGet]
    public async Task<IActionResult> GetState(string idOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        var state = await _prService.GetStateAsync(userId, idOrCode, ct);
        if (state is null)
        {
            return NotFound(new { error = "Scenario not found." });
        }

        return Ok(state);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(262_144)]
    public async Task<IActionResult> OpenOrPush(
        string idOrCode,
        [FromBody] OpenOrUpdatePullRequestRequest? request,
        CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        var displayName = HttpContext.GetDevExAuth()?.Profile.DisplayName ?? "Junior Developer";

        try
        {
            var result = await _prService.OpenOrPushAsync(userId, displayName, idOrCode, request, ct);
            return Ok(result);
        }
        catch (PullRequestNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (PullRequestConflictException ex)
        {
            return Conflict(new { error = ex.Message });
        }
        catch (PullRequestValidationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (SubmissionPayloadTooLargeException ex)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = ex.Message });
        }
        catch (SubmissionValidationException ex)
        {
            return BadRequest(new { error = ex.Message });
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
            _logger.LogError(ex, "Failed to open or update PR for {Scenario} and user {UserId}.", idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to process pull request." });
        }
    }

    [HttpPost("comments")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(
        string idOrCode,
        [FromBody] AddPullRequestCommentRequest? request,
        CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        var displayName = HttpContext.GetDevExAuth()?.Profile.DisplayName ?? "Junior Developer";

        try
        {
            var result = await _prService.AddCommentAsync(userId, displayName, idOrCode, request, ct);
            return Ok(result);
        }
        catch (PullRequestNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (PullRequestValidationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to add PR comment for {Scenario} and user {UserId}.", idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to post pull request comment." });
        }
    }

    [HttpPost("merge")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Merge(string idOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var result = await _prService.MergeAsync(userId, idOrCode, ct);
            return Ok(result);
        }
        catch (PullRequestNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (PullRequestConflictException ex)
        {
            return Conflict(new { error = ex.Message });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to merge PR for {Scenario} and user {UserId}.", idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to merge pull request." });
        }
    }
}
