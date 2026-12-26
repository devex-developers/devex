namespace devex.Services;

public interface IAuthSessionService
{
    Task<AuthResolutionResult> GetAuthenticatedUserAsync(
        HttpContext httpContext,
        CancellationToken ct = default);
}
