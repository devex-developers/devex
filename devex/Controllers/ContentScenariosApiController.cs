using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace devex.Controllers;

/// <summary>
/// Content Management CRUD, standardized templates, and isolated .NET/C# runner validation endpoints
/// (/api/content/*). Restricted strictly to Admin and Content Creator roles (Spec: FR-36, FR-38, R-01, R-02).
/// </summary>
[ApiController]
[Route("api/content")]
[RequireAuth(UserRoles.Admin, UserRoles.ContentCreator)]
[AutoValidateAntiforgeryToken]
[EnableRateLimiting("admin-api")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class ContentScenariosApiController : ControllerBase
{
    private readonly ContentManagementService _contentService;
    private readonly IRunnerSpecValidator _runnerValidator;

    public ContentScenariosApiController(
        ContentManagementService contentService,
        IRunnerSpecValidator runnerValidator)
    {
        _contentService = contentService;
        _runnerValidator = runnerValidator;
    }

    private void ApplySecurityHeaders() => RequirePageRoleAttribute.ApplySecurityHeaders(Response);

    private bool TryGetActorId(out Guid actorId) =>
        Guid.TryParse(HttpContext.GetDevExAuth()?.User.Id, out actorId);

    private string? ResolveClientIp() =>
        HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet("templates")]
    public IActionResult ListTemplates()
    {
        ApplySecurityHeaders();
        return Ok(new { templates = ScenarioAuthoringTemplates.GetAll() });
    }

    [HttpGet("runner-spec")]
    public IActionResult GetRunnerSpec()
    {
        ApplySecurityHeaders();
        return Ok(new { runnerSpec = _runnerValidator.GetEnvironmentSpec() });
    }

    [HttpGet("scenarios")]
    public async Task<IActionResult> ListScenarios(
        [FromQuery(Name = "q")] string? query,
        [FromQuery] string? difficulty,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        ApplySecurityHeaders();
        var result = await _contentService.ListScenariosAsync(query, difficulty, status, ct);
        return Ok(result);
    }

    [HttpGet("scenarios/{id:guid}")]
    public async Task<IActionResult> GetScenario(Guid id, CancellationToken ct)
    {
        ApplySecurityHeaders();
        var detail = await _contentService.GetScenarioAsync(id, ct);
        if (detail is null)
        {
            return NotFound(new { error = "Scenario not found." });
        }

        return Ok(new { scenario = detail });
    }

    [HttpPost("scenarios")]
    public async Task<IActionResult> CreateScenario(
        [FromBody] SaveScenarioRequest? request,
        CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        if (request is null)
        {
            return BadRequest(new { error = "Scenario payload is required." });
        }

        try
        {
            var created = await _contentService.CreateScenarioAsync(actorId, request, ResolveClientIp(), ct);
            return StatusCode(StatusCodes.Status201Created, new
            {
                message = created.IsPublished ? "Scenario created and published." : "Scenario draft created.",
                scenario = created
            });
        }
        catch (ContentManagementException ex)
        {
            return StatusCode(ex.StatusCode, ex.Details is not null
                ? new { error = ex.Message, details = ex.Details }
                : new { error = ex.Message });
        }
    }

    [HttpPut("scenarios/{id:guid}")]
    public async Task<IActionResult> UpdateScenario(
        Guid id,
        [FromBody] SaveScenarioRequest? request,
        CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        if (request is null)
        {
            return BadRequest(new { error = "Scenario payload is required." });
        }

        try
        {
            var updated = await _contentService.UpdateScenarioAsync(actorId, id, request, ResolveClientIp(), ct);
            return Ok(new
            {
                message = "Scenario saved.",
                scenario = updated
            });
        }
        catch (ContentManagementException ex)
        {
            return StatusCode(ex.StatusCode, ex.Details is not null
                ? new { error = ex.Message, details = ex.Details }
                : new { error = ex.Message });
        }
    }

    [HttpPost("scenarios/{id:guid}/publish")]
    public async Task<IActionResult> PublishScenario(Guid id, CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var updated = await _contentService.SetScenarioLifecycleAsync(actorId, id, "published", ResolveClientIp(), ct);
            return Ok(new { message = "Scenario published to learner catalog.", scenario = updated });
        }
        catch (ContentManagementException ex)
        {
            return StatusCode(ex.StatusCode, ex.Details is not null
                ? new { error = ex.Message, details = ex.Details }
                : new { error = ex.Message });
        }
    }

    [HttpPost("scenarios/{id:guid}/archive")]
    public async Task<IActionResult> ArchiveScenario(Guid id, CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var updated = await _contentService.SetScenarioLifecycleAsync(actorId, id, "archived", ResolveClientIp(), ct);
            return Ok(new { message = "Scenario archived and removed from learner catalog.", scenario = updated });
        }
        catch (ContentManagementException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
    }

    [HttpPost("scenarios/{id:guid}/unarchive")]
    public async Task<IActionResult> UnarchiveScenario(Guid id, CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var updated = await _contentService.SetScenarioLifecycleAsync(actorId, id, "draft", ResolveClientIp(), ct);
            return Ok(new { message = "Scenario restored to draft.", scenario = updated });
        }
        catch (ContentManagementException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
    }

    [HttpDelete("scenarios/{id:guid}")]
    public async Task<IActionResult> DeleteScenario(Guid id, CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            await _contentService.DeleteDraftScenarioAsync(actorId, id, ResolveClientIp(), ct);
            return Ok(new { message = "Draft scenario deleted." });
        }
        catch (ContentManagementException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
    }

    [HttpPost("scenarios/validate-runner")]
    public async Task<IActionResult> ValidateInRunner(
        [FromBody] ValidateRunnerRequest? request,
        CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (request is null)
        {
            return BadRequest(new { error = "Validation payload is required." });
        }

        try
        {
            var result = await _contentService.ValidateInRunnerAsync(request, ct);
            return Ok(result);
        }
        catch (ExecutionQueueFullException ex)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = ex.Message });
        }
        catch (ExecutionBackendUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = ex.Message });
        }
        catch (InvalidCodeSubmissionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
    }
}
