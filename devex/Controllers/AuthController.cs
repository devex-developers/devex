using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Serves the auth pages. Data goes through the existing /api/auth/* endpoints (AuthApiController).
/// /auth/sign-in is the URL ProtectedRoutesMiddleware already redirects to.
/// </summary>
[Route("auth")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class AuthController : Controller
{
    [HttpGet("sign-in")]
    public IActionResult SignIn() => AuthPage("login");

    [HttpGet("sign-up")]
    public IActionResult SignUp() => AuthPage("register");

    [HttpGet("forgot-password")]
    public IActionResult ForgotPassword() => View("Recover");

    // Target of the reset link sent by POST /api/auth/password-reset/request
    [HttpGet("reset-password")]
    public IActionResult ResetPassword([FromQuery] string? token)
    {
        ViewData["Token"] = token;
        return View("Recover");
    }

    private IActionResult AuthPage(string mode)
    {
        ViewData["Mode"] = mode;
        return View("Index");
    }
}
