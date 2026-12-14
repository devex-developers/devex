using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// /simulations scenario catalog page. ProtectedRoutesMiddleware redirects signed-out visitors.
/// </summary>
[Route("simulations")]
public sealed class SimulationsController : Controller
{
    private readonly ScenarioService _scenarioService;

    public SimulationsController(ScenarioService scenarioService)
    {
        _scenarioService = scenarioService;
    }

    [HttpGet("")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(
        [FromQuery(Name = "q")] string? query,
        [FromQuery] string? difficulty,
        [FromQuery] string[]? skill,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fsimulations");
        }

        var normalizedDifficulty = ScenarioService.TryParseDifficultyFilter(difficulty, out var parsedDifficulty)
            ? (parsedDifficulty?.ToString().ToLowerInvariant() ?? string.Empty)
            : string.Empty;

        var normalizedStatus = EnrollmentService.TryParseStatusFilter(status, out var parsedStatus)
            ? (parsedStatus?.ToString().ToLowerInvariant() ?? string.Empty)
            : string.Empty;

        var selectedSkills = ScenarioService.NormalizeSkillFilters(skill);
        Guid? userId = Guid.TryParse(auth.User.Id, out var parsedUserId) ? parsedUserId : null;
        var catalog = await _scenarioService.ListPublishedScenariosAsync(
            query,
            parsedDifficulty,
            selectedSkills,
            roleTrack: null,
            userId: userId,
            enrollmentStatus: parsedStatus,
            ct);

        var roleLabel = auth.Profile.Role switch
        {
            "content_creator" => "Content Creator",
            "admin" => "Admin",
            _ => "Learner"
        };

        var vm = new SimulationsCatalogViewModel(
            catalog,
            query?.Trim() ?? string.Empty,
            normalizedDifficulty,
            selectedSkills,
            normalizedStatus,
            auth.Profile.DisplayName,
            roleLabel,
            string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal));

        return View(vm);
    }
}
