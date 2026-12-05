using devex.Filters;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// /profile page. ProtectedRoutesMiddleware already redirects signed-out visitors and
/// stores the authenticated context, so we only read it here.
/// </summary>
[Route("profile")]
public sealed class ProfileController : Controller
{
    [HttpGet("")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Index()
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fprofile");
        }

        return View(auth);
    }
}
