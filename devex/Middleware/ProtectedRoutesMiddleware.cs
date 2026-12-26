using devex.Filters;
using devex.Services;

namespace devex.Middleware;

/// <summary>
/// ASP.NET Core Middleware equivalent of Next.js `proxy.ts`.
/// Protects authenticated application sections (/dashboard, /simulations, /profile, /admin, /content)
/// and redirects unauthenticated browser requests to /auth/sign-in.
/// </summary>
public sealed class ProtectedRoutesMiddleware
{
    private static readonly PathString[] ProtectedPrefixes =
    [
        new PathString("/dashboard"),
        new PathString("/simulations"),
        new PathString("/profile"),
        new PathString("/admin"),
        new PathString("/content")
    ];

    private readonly RequestDelegate _next;

    public ProtectedRoutesMiddleware(RequestDelegate next)
    {
        _next = next;
    }

    public async Task InvokeAsync(HttpContext context, IAuthSessionService sessionService)
    {
        var path = context.Request.Path;
        var isProtected = ProtectedPrefixes.Any(prefix => path.StartsWithSegments(prefix, StringComparison.OrdinalIgnoreCase));

        if (!isProtected)
        {
            await _next(context);
            return;
        }

        var authResult = await sessionService.GetAuthenticatedUserAsync(context, context.RequestAborted);
        if (!authResult.Ok || authResult.Data is null)
        {
            if (authResult.StatusCode == StatusCodes.Status403Forbidden)
            {
                context.Response.Redirect("/auth/sign-in?deactivated=1");
                return;
            }

            var returnUrl = Uri.EscapeDataString($"{context.Request.Path}{context.Request.QueryString}");
            context.Response.Redirect($"/auth/sign-in?returnUrl={returnUrl}");
            return;
        }

        if (path.StartsWithSegments("/admin", StringComparison.OrdinalIgnoreCase)
            || path.StartsWithSegments("/content", StringComparison.OrdinalIgnoreCase))
        {
            RequirePageRoleAttribute.ApplySecurityHeaders(context.Response);
        }

        context.Items[RequireAuthAttribute.AuthenticatedContextItemKey] = authResult.Data;
        await _next(context);
    }
}
