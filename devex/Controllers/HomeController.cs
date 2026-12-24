using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using devex.Filters;
using devex.Models;
using devex.Services;

namespace devex.Controllers;

public class HomeController : Controller
{
    private readonly IAuthSessionService _authSession;
    private readonly ILogger<HomeController> _logger;

    public HomeController(IAuthSessionService authSession, ILogger<HomeController> logger)
    {
        _authSession = authSession;
        _logger = logger;
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        await TryResolveAuthAsync(ct);
        return View();
    }

    public IActionResult Privacy()
    {
        return View();
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }

    private async Task TryResolveAuthAsync(CancellationToken ct)
    {
        if (!HasPotentialAuthCookie(HttpContext.Request))
            return;

        try
        {
            var result = await _authSession.GetAuthenticatedUserAsync(HttpContext, ct);
            if (result.Ok && result.Data is not null)
            {
                HttpContext.Items[RequireAuthAttribute.AuthenticatedContextItemKey] = result.Data;
            }
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Unable to resolve optional session on homepage; rendering guest view.");
        }
    }

    private static bool HasPotentialAuthCookie(HttpRequest request)
    {
        if (request.Cookies.Count == 0)
            return false;

        foreach (var cookieName in request.Cookies.Keys)
        {
            if (cookieName.Contains("auth", StringComparison.OrdinalIgnoreCase) ||
                cookieName.Contains("session", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }

        return false;
    }
}
