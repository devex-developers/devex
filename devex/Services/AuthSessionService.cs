using devex.Models;

namespace devex.Services;

public sealed class AuthResolutionResult
{
    public bool Ok { get; init; }
    public int StatusCode { get; init; }
    public string? Error { get; init; }
    public AuthenticatedContext? Data { get; init; }

    public static AuthResolutionResult Success(AuthenticatedContext data) =>
        new() { Ok = true, StatusCode = 200, Data = data };

    public static AuthResolutionResult Failure(int statusCode, string error) =>
        new() { Ok = false, StatusCode = statusCode, Error = error };
}

/// <summary>
/// Resolves the active Neon Auth session + DevEx developer profile (FR-02, FR-03, FR-37, FR-38).
/// Direct port of `lib/auth/session.ts`.
/// </summary>
public sealed class AuthSessionService : IAuthSessionService
{
    private readonly NeonAuthService _neonAuth;
    private readonly IDeveloperProfileService _profileService;

    public AuthSessionService(NeonAuthService neonAuth, IDeveloperProfileService profileService)
    {
        _neonAuth = neonAuth;
        _profileService = profileService;
    }

    public async Task<AuthResolutionResult> GetAuthenticatedUserAsync(
        HttpContext httpContext,
        CancellationToken ct = default)
    {
        var sessionResult = await _neonAuth.GetSessionAsync(httpContext, ct);

        if (!sessionResult.IsSuccess ||
            sessionResult.Data?.User is null ||
            sessionResult.Data?.Session is null)
        {
            return AuthResolutionResult.Failure(401, "Authentication required. Please sign in.");
        }

        var user = sessionResult.Data.User;
        var session = sessionResult.Data.Session;

        var profile = await _profileService.GetDeveloperProfileAsync(user.Id, ct);
        if (profile is null)
        {
            var fallbackName = !string.IsNullOrWhiteSpace(user.Name)
                ? user.Name
                : user.Email.Split('@')[0];

            profile = await _profileService.CreateDeveloperProfileAsync(new CreateDeveloperProfileInput
            {
                UserId = user.Id,
                DisplayName = fallbackName
            }, ct);
        }

        if (!profile.IsActive)
        {
            return AuthResolutionResult.Failure(
                403,
                "This account has been deactivated by an administrator.");
        }

        return AuthResolutionResult.Success(new AuthenticatedContext
        {
            User = user,
            Session = session,
            Profile = profile
        });
    }
}
