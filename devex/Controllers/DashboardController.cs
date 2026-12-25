using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Learner Dashboard (/dashboard) with Overview &amp; Results (FR-32), Team Collaboration Hub,
/// and dedicated completed simulation result drill-down views (/dashboard/results/{code}, FR-33).
/// </summary>
[Route("dashboard")]
public sealed class DashboardController : Controller
{
    private readonly LearnerProgressService _progressService;
    private readonly TeamFeedService _teamFeed;
    private readonly IServiceScopeFactory _scopeFactory;

    public DashboardController(
        LearnerProgressService progressService,
        TeamFeedService teamFeed,
        IServiceScopeFactory scopeFactory)
    {
        _progressService = progressService;
        _teamFeed = teamFeed;
        _scopeFactory = scopeFactory;
    }

    [HttpGet("")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(
        [FromQuery] string? tab,
        [FromQuery] string? scenario,
        CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null || !Guid.TryParse(auth.User.Id, out var userId))
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fdashboard");
        }

        // Enforce role boundaries (FR-38): route internal staff to their dedicated console.
        if (string.Equals(auth.Profile.Role, UserRoles.Admin, StringComparison.Ordinal))
        {
            return Redirect("/admin");
        }

        if (string.Equals(auth.Profile.Role, UserRoles.ContentCreator, StringComparison.Ordinal))
        {
            return Redirect("/content");
        }

        if (string.Equals(tab, "feed", StringComparison.OrdinalIgnoreCase)
            || !string.IsNullOrWhiteSpace(scenario))
        {
            var teamUrl = string.IsNullOrWhiteSpace(scenario)
                ? "/dashboard/team"
                : $"/dashboard/team?scenario={Uri.EscapeDataString(scenario)}";
            return Redirect(teamUrl);
        }

        // Run independent progress + team hub reads concurrently using isolated pooled DbContext scopes.
        var progressTask = _progressService.GetDashboardProgressAsync(userId, ct);
        var hubTask = Task.Run(async () =>
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            var scopedTeamFeed = scope.ServiceProvider.GetRequiredService<TeamFeedService>();
            return await scopedTeamFeed.GetDashboardHubAsync(
                userId,
                null,
                personaFilter: null,
                unreadOnly: false,
                ct);
        }, ct);

        await Task.WhenAll(progressTask, hubTask);
        var progress = progressTask.Result;
        var hub = hubTask.Result;

        var roleLabel = auth.Profile.Role switch
        {
            "content_creator" => "Content Creator",
            "admin" => "Admin",
            _ => "Junior C# Developer"
        };

        var initials = TeamEventScriptCatalog.ComputeInitials(auth.Profile.DisplayName);
        var isLearner = string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal);

        var vm = new DashboardViewModel(
            progress,
            hub,
            "overview",
            auth.Profile.DisplayName,
            roleLabel,
            initials,
            CanPostReports: isLearner,
            CanManageEnrollments: isLearner);

        return View(vm);
    }

    [HttpGet("team")]
    [RequirePageRole(UserRoles.Learner)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Team(
        [FromQuery] string? scenario,
        CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null || !Guid.TryParse(auth.User.Id, out var userId))
        {
            var returnUrl = string.IsNullOrWhiteSpace(scenario)
                ? "%2Fdashboard%2Fteam"
                : Uri.EscapeDataString($"/dashboard/team?scenario={scenario}");
            return Redirect($"/auth/sign-in?returnUrl={returnUrl}");
        }

        var effectiveScenario = !string.IsNullOrWhiteSpace(scenario)
            ? scenario
            : Request.Cookies[ScenarioContextService.CookieName];

        var hub = await _teamFeed.GetDashboardHubAsync(
            userId,
            effectiveScenario,
            personaFilter: null,
            unreadOnly: false,
            ct);

        var initials = TeamEventScriptCatalog.ComputeInitials(auth.Profile.DisplayName);
        var isLearner = string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal);

        var vm = new DashboardViewModel(
            LearnerProgressService.CreateEmptyDashboard(),
            hub,
            "feed",
            auth.Profile.DisplayName,
            "Junior C# Developer",
            initials,
            CanPostReports: isLearner,
            CanManageEnrollments: isLearner);

        return View(vm);
    }

    [HttpGet("results/{code}")]
    [RequirePageRole(UserRoles.Learner)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Result(
        string code,
        [FromQuery] Guid? attempt,
        CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null || !Guid.TryParse(auth.User.Id, out var userId))
        {
            var returnUrl = Uri.EscapeDataString($"/dashboard/results/{code}");
            return Redirect($"/auth/sign-in?returnUrl={returnUrl}");
        }

        var lookup = await _progressService.GetCompletedSimulationResultAsync(userId, code, attempt, ct);
        var initials = TeamEventScriptCatalog.ComputeInitials(auth.Profile.DisplayName);

        var vm = new CompletedSimulationResultViewModel(
            lookup.Status,
            lookup.Result,
            lookup.ScenarioCode ?? code,
            lookup.ScenarioTitle,
            auth.Profile.DisplayName,
            initials);

        return View(vm);
    }

    [HttpGet("results/{code}/certificate")]
    [RequirePageRole(UserRoles.Learner)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Certificate(string code, CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null || !Guid.TryParse(auth.User.Id, out var userId))
        {
            var returnUrl = Uri.EscapeDataString($"/dashboard/results/{code}/certificate");
            return Redirect($"/auth/sign-in?returnUrl={returnUrl}");
        }

        var lookup = await _progressService.GetCompletionCertificateAsync(
            userId,
            auth.Profile.DisplayName,
            code,
            ct);

        var initials = TeamEventScriptCatalog.ComputeInitials(auth.Profile.DisplayName);

        var vm = new CompletionCertificateViewModel(
            lookup.Status,
            lookup.Certificate,
            lookup.ScenarioCode ?? code,
            lookup.ScenarioTitle,
            auth.Profile.DisplayName,
            initials);

        return View(vm);
    }

    [HttpGet("skills")]
    [RequirePageRole(UserRoles.Learner)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Skills(CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null || !Guid.TryParse(auth.User.Id, out var userId))
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fdashboard%2Fskills");
        }

        var progress = await _progressService.GetDashboardProgressAsync(userId, ct);
        var initials = TeamEventScriptCatalog.ComputeInitials(auth.Profile.DisplayName);

        var vm = new SkillsPageViewModel(
            progress,
            auth.Profile.DisplayName,
            "Junior C# Developer",
            initials);

        return View(vm);
    }
}
