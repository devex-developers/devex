using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace devex.Filters;

/// <summary>
/// MVC page-level role boundary enforcement (Spec: FR-38).
/// Ensures unauthenticated users redirect to sign-in, unauthorized roles receive an HTTP 403
/// Access Denied view, and sensitive administrative/content views are never cached or framed.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, AllowMultiple = false)]
public sealed class RequirePageRoleAttribute : Attribute, IAsyncActionFilter
{
    public string[] AllowedRoles { get; }

    public RequirePageRoleAttribute(params string[] allowedRoles)
    {
        AllowedRoles = allowedRoles;
    }

    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        var httpContext = context.HttpContext;
        var auth = httpContext.GetDevExAuth();

        if (auth is null)
        {
            var sessionService = httpContext.RequestServices.GetRequiredService<IAuthSessionService>();
            var resolved = await sessionService.GetAuthenticatedUserAsync(httpContext, httpContext.RequestAborted);
            if (!resolved.Ok || resolved.Data is null)
            {
                if (resolved.StatusCode == StatusCodes.Status403Forbidden)
                {
                    context.Result = BuildAccessDeniedResult(
                        httpContext,
                        "Account Deactivated",
                        resolved.Error ?? "This account has been deactivated by an administrator.",
                        homeHref: "/auth/sign-in",
                        homeLabel: "Back to Sign In");
                    return;
                }

                var returnUrl = Uri.EscapeDataString($"{httpContext.Request.Path}{httpContext.Request.QueryString}");
                context.Result = new RedirectResult($"/auth/sign-in?returnUrl={returnUrl}");
                return;
            }

            auth = resolved.Data;
            httpContext.Items[RequireAuthAttribute.AuthenticatedContextItemKey] = auth;
        }

        if (AllowedRoles.Length > 0 &&
            !AllowedRoles.Contains(auth.Profile.Role, StringComparer.Ordinal))
        {
            var (homeHref, homeLabel) = auth.Profile.Role switch
            {
                UserRoles.Admin => ("/admin", "Go to Admin Console"),
                UserRoles.ContentCreator => ("/content", "Go to Content Studio"),
                _ => ("/dashboard", "Go to Dashboard")
            };

            var message = string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal)
                ? "Administrative and content management tools are restricted to authorized internal roles."
                : "Your current role does not have access to this workspace. Administrators and Content Creators operate outside the learner simulation track.";

            context.Result = BuildAccessDeniedResult(
                httpContext,
                "Access Restricted",
                message,
                homeHref,
                homeLabel);
            return;
        }

        ApplySecurityHeaders(httpContext.Response);
        await next();
    }

    public static void ApplySecurityHeaders(HttpResponse response)
    {
        response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
        response.Headers.Pragma = "no-cache";
        response.Headers["X-Robots-Tag"] = "noindex, nofollow";
        response.Headers["X-Frame-Options"] = "DENY";
        response.Headers["X-Content-Type-Options"] = "nosniff";
    }

    public static IActionResult BuildAccessDeniedResult(
        HttpContext httpContext,
        string title,
        string message,
        string homeHref,
        string homeLabel)
    {
        ApplySecurityHeaders(httpContext.Response);

        var viewData = new ViewDataDictionary(new EmptyModelMetadataProvider(), new ModelStateDictionary())
        {
            ["Title"] = title,
            ["DeniedTitle"] = title,
            ["DeniedMessage"] = message,
            ["HomeHref"] = homeHref,
            ["HomeLabel"] = homeLabel
        };

        return new ViewResult
        {
            ViewName = "~/Views/Shared/AccessDenied.cshtml",
            StatusCode = StatusCodes.Status403Forbidden,
            ViewData = viewData
        };
    }
}
