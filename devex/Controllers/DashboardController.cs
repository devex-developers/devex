using devex.Filters;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Placeholder /dashboard page. ProtectedRoutesMiddleware already redirects signed-out visitors.
/// </summary>
[Route("dashboard")]
public sealed class DashboardController : Controller
{
    [HttpGet("")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Index()
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fdashboard");
        }

        return View();
    }
}
