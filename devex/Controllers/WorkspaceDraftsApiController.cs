using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Per-user, per-scenario workspace code draft persistence endpoints.
/// </summary>
[ApiController]
[Route("api/workspace/{idOrCode}/draft")]
[RequireAuth(UserRoles.Learner)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class WorkspaceDraftsApiController : DevExApiControllerBase
{
    private readonly WorkspaceDraftService _draftService;
    private readonly ILogger<WorkspaceDraftsApiController> _logger;

    public WorkspaceDraftsApiController(
        WorkspaceDraftService draftService,
        ILogger<WorkspaceDraftsApiController> logger)
    {
        _draftService = draftService;
        _logger = logger;
    }

    [HttpGet]
    public async Task<IActionResult> GetDraft(string idOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var draft = await _draftService.GetDraftAsync(userId, idOrCode, ct);
            if (draft is null)
            {
                return NotFound(new { error = "Scenario not found." });
            }

            return Ok(draft);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load workspace draft for {Scenario} and user {UserId}.", idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load saved code." });
        }
    }

    [HttpPut]
    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(262_144)]
    public async Task<IActionResult> SaveDraft(
        string idOrCode,
        [FromBody] SaveWorkspaceDraftRequest? request,
        CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var result = await _draftService.SaveDraftAsync(userId, idOrCode, request, ct);
            return Ok(result);
        }
        catch (DraftScenarioNotFoundException ex)
        {
            return NotFound(new { error = ex.Message });
        }
        catch (DraftPayloadTooLargeException ex)
        {
            return StatusCode(StatusCodes.Status413PayloadTooLarge, new { error = ex.Message });
        }
        catch (DraftValidationException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (DraftConflictException ex)
        {
            return Conflict(new { error = ex.Message, reasonCode = ex.ReasonCode });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to save workspace draft for {Scenario} and user {UserId}.", idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to save code draft." });
        }
    }

    [HttpDelete]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetDraft(string idOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var result = await _draftService.ResetDraftAsync(userId, idOrCode, ct);
            if (result is null)
            {
                return NotFound(new { error = "Scenario not found." });
            }

            return Ok(result);
        }
        catch (DraftConflictException ex)
        {
            return Conflict(new { error = ex.Message, reasonCode = ex.ReasonCode });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to reset workspace draft for {Scenario} and user {UserId}.", idOrCode, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to reset saved code." });
        }
    }
}
