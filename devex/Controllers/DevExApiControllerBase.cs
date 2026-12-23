using devex.Filters;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Shared base controller for DevEx JSON API endpoints providing authenticated
/// user resolution and standardized error response helpers.
/// </summary>
public abstract class DevExApiControllerBase : ControllerBase
{
    protected bool TryGetUserGuid(out Guid userId) =>
        TryGetUserGuid(HttpContext, out userId);

    protected static bool TryGetUserGuid(HttpContext httpContext, out Guid userId)
    {
        var raw = httpContext.GetDevExAuth()?.User.Id;
        return Guid.TryParse(raw, out userId);
    }

    protected static IActionResult JsonError(string message, int statusCode, object? details = null)
    {
        object payload = details is not null
            ? new { error = message, details }
            : new { error = message };

        return new JsonResult(payload) { StatusCode = statusCode };
    }
}
