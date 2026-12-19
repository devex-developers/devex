using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Dashboard Team Collaboration Hub page (/dashboard).
/// </summary>
[Route("dashboard")]
public sealed class DashboardController : Controller
{
    private readonly TeamFeedService _teamFeed;

    public DashboardController(TeamFeedService teamFeed)
    {
        _teamFeed = teamFeed;
    }

    [HttpGet("")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index([FromQuery] string? scenario, CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fdashboard");
        }

        if (!Guid.TryParse(auth.User.Id, out var userId))
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fdashboard");
        }

        var hub = await _teamFeed.GetDashboardHubAsync(
            userId,
            scenario,
            personaFilter: null,
            unreadOnly: false,
            ct);

        var roleLabel = auth.Profile.Role switch
        {
            "content_creator" => "Content Creator",
            "admin" => "Admin",
            _ => "Junior C# Developer"
        };

        var initials = TeamEventScriptCatalog.ComputeInitials(auth.Profile.DisplayName);

        var vm = new DashboardViewModel(
            hub,
            auth.Profile.DisplayName,
            roleLabel,
            initials,
            string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal));

        return View(vm);
    }
}
