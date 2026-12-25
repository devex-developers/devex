using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

[ApiController]
[Route("api/scenario-context")]
[RequireAuth(UserRoles.Learner)]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class ScenarioContextApiController : DevExApiControllerBase
{
    private readonly ScenarioContextService _contextService;

    public ScenarioContextApiController(ScenarioContextService contextService)
    {
        _contextService = contextService;
    }

    [HttpGet]
    public async Task<IActionResult> Get([FromQuery] string? scenario, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        var preferred = !string.IsNullOrWhiteSpace(scenario)
            ? scenario
            : Request.Cookies[ScenarioContextService.CookieName];

        var result = await _contextService.GetContextAsync(userId, preferred, ct);
        return Ok(result);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Set([FromBody] SetScenarioContextRequest? request, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        if (request is null || string.IsNullOrWhiteSpace(request.ScenarioCode))
        {
            return BadRequest(new { error = "Scenario code is required." });
        }

        var match = await _contextService.ResolveEnrolledAsync(userId, request.ScenarioCode, ct);
        if (match is null)
        {
            return NotFound(new { error = "Enrolled scenario not found." });
        }

        ScenarioContextService.WriteCookie(Response, match.ScenarioCode);
        return Ok(new
        {
            selectedScenarioCode = match.ScenarioCode,
            isReadOnlyArchive = match.IsCompleted
        });
    }
}
