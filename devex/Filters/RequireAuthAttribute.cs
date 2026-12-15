using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace devex.Filters;

/// <summary>
/// Action filter enforcing an authenticated, active DevEx account (FR-02, FR-37)
/// and optional role-based access control (FR-38).
/// Direct MVC equivalent of `requireAuth()` and `requireRole([...])`.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class RequireAuthAttribute : Attribute, IAsyncActionFilter, IOrderedFilter
{
    public const string AuthenticatedContextItemKey = "DevEx.AuthenticatedContext";

    public int Order { get; set; } = 0;

    public string[] AllowedRoles { get; }

    public RequireAuthAttribute(params string[] allowedRoles)
    {
        AllowedRoles = allowedRoles;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var sessionService = context.HttpContext.RequestServices.GetRequiredService<AuthSessionService>();
        var result = await sessionService.GetAuthenticatedUserAsync(
            context.HttpContext,
            context.HttpContext.RequestAborted);

        if (!result.Ok || result.Data is null)
        {
            context.Result = new JsonResult(new { error = result.Error })
            {
                StatusCode = result.StatusCode
            };
            return;
        }

        if (AllowedRoles.Length > 0 &&
            !AllowedRoles.Contains(result.Data.Profile.Role, StringComparer.Ordinal))
        {
            context.Result = new JsonResult(new
            {
                error = "Forbidden: your account role does not have access to this resource."
            })
            {
                StatusCode = StatusCodes.Status403Forbidden
            };
            return;
        }

        context.HttpContext.Items[AuthenticatedContextItemKey] = result.Data;
        await next();
    }
}

public static class HttpContextAuthExtensions
{
    public static AuthenticatedContext? GetDevExAuth(this HttpContext httpContext) =>
        httpContext.Items.TryGetValue(RequireAuthAttribute.AuthenticatedContextItemKey, out var value)
            ? value as AuthenticatedContext
            : null;
}
