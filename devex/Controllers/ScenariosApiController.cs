using devex.Filters;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

[Route("api/scenarios")]
[RequireAuth]
public sealed class ScenariosApiController : ControllerBase
{
    private readonly IScenarioService _scenarioService;
    private readonly ILogger<ScenariosApiController> _logger;

    public ScenariosApiController(
        IScenarioService scenarioService,
        ILogger<ScenariosApiController> logger)
    {
        _scenarioService = scenarioService;
        _logger = logger;
    }

    private static IActionResult JsonError(string message, int statusCode, object? details = null)
    {
        object payload = details is not null
            ? new { error = message, details }
            : new { error = message };

        return new JsonResult(payload) { StatusCode = statusCode };
    }

    /// <summary>
    /// GET /api/scenarios
    /// FR-05, FR-07, FR-08: Lists published scenarios with optional search query, difficulty, skill/topic, roleTrack, and enrollment status filters.
    /// </summary>
    [HttpGet]
    public async Task<IActionResult> ListScenarios(
        [FromQuery(Name = "q")] string? query,
        [FromQuery] string? difficulty,
        [FromQuery] string[]? skill,
        [FromQuery] string? roleTrack,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        if (!ScenarioService.TryParseDifficultyFilter(difficulty, out var parsedDifficulty))
        {
            return JsonError("Invalid filter parameters.", StatusCodes.Status400BadRequest, new
            {
                fields = new Dictionary<string, string[]>
                {
                    ["difficulty"] = ["Difficulty must be one of: beginner, intermediate, advanced."]
                }
            });
        }

        if (!EnrollmentService.TryParseStatusFilter(status, out var parsedStatus))
        {
            return JsonError("Invalid filter parameters.", StatusCodes.Status400BadRequest, new
            {
                fields = new Dictionary<string, string[]>
                {
                    ["status"] = ["Status must be one of: active, paused, completed, dropped."]
                }
            });
        }

        var auth = HttpContext.GetDevExAuth();
        Guid? userId = Guid.TryParse(auth?.User.Id, out var parsedUserId) ? parsedUserId : null;

        try
        {
            var selectedSkills = ScenarioService.NormalizeSkillFilters(skill);
            var result = await _scenarioService.ListPublishedScenariosAsync(
                query,
                parsedDifficulty,
                selectedSkills,
                roleTrack,
                userId,
                parsedStatus,
                ct);

            return new JsonResult(result) { StatusCode = StatusCodes.Status200OK };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list scenarios.");
            return JsonError("Failed to load scenario catalog.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// GET /api/scenarios/{idOrCode}
    /// Returns full details for a single published scenario by UUID or scenario code, including the caller's enrollment state.
    /// </summary>
    [HttpGet("{idOrCode}")]
    public async Task<IActionResult> GetScenario(string idOrCode, CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        Guid? userId = Guid.TryParse(auth?.User.Id, out var parsedUserId) ? parsedUserId : null;

        try
        {
            var scenario = await _scenarioService.GetPublishedScenarioAsync(idOrCode, userId, ct);
            if (scenario is null)
            {
                return JsonError("Scenario not found.", StatusCodes.Status404NotFound);
            }

            return new JsonResult(new { scenario }) { StatusCode = StatusCodes.Status200OK };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load scenario {IdOrCode}.", idOrCode);
            return JsonError("Failed to load scenario details.", StatusCodes.Status500InternalServerError);
        }
    }
}
