using System.Text.Json;
using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

[Route("api/auth")]
[AutoValidateAntiforgeryToken]
public sealed class AuthApiController : DevExApiControllerBase
{
    private readonly NeonAuthService _neonAuth;
    private readonly IDeveloperProfileService _profileService;
    private readonly AuthSessionCache _sessionCache;
    private readonly ILogger<AuthApiController> _logger;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public AuthApiController(
        NeonAuthService neonAuth,
        IDeveloperProfileService profileService,
        AuthSessionCache sessionCache,
        ILogger<AuthApiController> logger)
    {
        _neonAuth = neonAuth;
        _profileService = profileService;
        _sessionCache = sessionCache;
        _logger = logger;
    }

    /// <summary>
    /// POST /api/auth/register
    /// FR-01, FR-02, FR-03, FR-38
    /// </summary>
    [HttpPost("register")]
    public async Task<IActionResult> Register(CancellationToken ct)
    {
        RegisterRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<RegisterRequest>(Request.Body, JsonOptions, ct);
        }
        catch (JsonException)
        {
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);
        }

        if (body is null)
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);

        var parsed = AuthValidation.ValidateRegister(body);
        if (!parsed.IsValid || parsed.Data is null)
        {
            return JsonError("Validation failed.", StatusCodes.Status400BadRequest, new
            {
                fields = parsed.FieldErrors
            });
        }

        var input = parsed.Data;

        try
        {
            if (!string.IsNullOrWhiteSpace(input.Username))
            {
                var available = await _profileService.IsUsernameAvailableAsync(input.Username, ct: ct);
                if (!available)
                {
                    return JsonError("That username is already taken.", StatusCodes.Status409Conflict, new
                    {
                        fields = new Dictionary<string, string[]>
                        {
                            ["username"] = ["That username is already taken."]
                        }
                    });
                }
            }

            var origin = _neonAuth.ResolveOrigin(Request);
            var signUpResult = await _neonAuth.SignUpEmailAsync(
                HttpContext,
                input.Email,
                input.Password,
                input.DisplayName,
                $"{origin}/dashboard",
                ct);

            if (!signUpResult.IsSuccess || signUpResult.Data?.User is null)
            {
                var status = signUpResult.StatusCode is >= 400 and < 600
                    ? signUpResult.StatusCode
                    : StatusCodes.Status400BadRequest;

                var isDuplicate =
                    status is 422 or 409 ||
                    string.Equals(signUpResult.ErrorCode, "USER_ALREADY_EXISTS", StringComparison.Ordinal) ||
                    string.Equals(signUpResult.ErrorCode, "USER_ALREADY_EXISTS_USE_ANOTHER_EMAIL", StringComparison.Ordinal);

                return JsonError(
                    isDuplicate
                        ? "An account with this email address already exists."
                        : signUpResult.ErrorMessage ?? "Unable to complete registration.",
                    isDuplicate ? StatusCodes.Status409Conflict : status);
            }

            var user = signUpResult.Data.User;
            DeveloperProfile profile;
            try
            {
                profile = await _profileService.CreateDeveloperProfileAsync(new CreateDeveloperProfileInput
                {
                    UserId = user.Id,
                    DisplayName = input.DisplayName,
                    Username = input.Username,
                    Bio = input.Bio,
                    ExperienceLevel = input.ExperienceLevel,
                    SchoolOrOrganization = input.SchoolOrOrganization,
                    GithubUrl = input.GithubUrl,
                    PortfolioUrl = input.PortfolioUrl,
                    Skills = input.Skills
                }, ct);
            }
            catch (Exception profileEx)
            {
                _logger.LogError(profileEx, "[POST /api/auth/register] Profile creation failed");
                return JsonError(
                    "Account was created, but developer profile initialization failed. Please sign in to complete your profile.",
                    StatusCodes.Status500InternalServerError);
            }

            _sessionCache.InvalidateRequest(HttpContext);
            return new JsonResult(new
            {
                message = "Account registered successfully.",
                user = new
                {
                    id = user.Id,
                    email = user.Email,
                    name = user.Name,
                    emailVerified = user.EmailVerified
                },
                profile
            })
            {
                StatusCode = StatusCodes.Status201Created
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[POST /api/auth/register] Unexpected error");
            return JsonError("Registration service is currently unavailable.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// POST /api/auth/login
    /// FR-02, FR-37
    /// </summary>
    [HttpPost("login")]
    public async Task<IActionResult> Login(CancellationToken ct)
    {
        LoginRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<LoginRequest>(Request.Body, JsonOptions, ct);
        }
        catch (JsonException)
        {
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);
        }

        if (body is null)
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);

        var parsed = AuthValidation.ValidateLogin(body);
        if (!parsed.IsValid)
        {
            return JsonError("Validation failed.", StatusCodes.Status400BadRequest, new
            {
                fields = parsed.FieldErrors
            });
        }

        var (email, password, rememberMe) = parsed.Data;

        try
        {
            var origin = _neonAuth.ResolveOrigin(Request);
            var signInResult = await _neonAuth.SignInEmailAsync(
                HttpContext,
                email,
                password,
                rememberMe,
                $"{origin}/dashboard",
                ct);

            if (!signInResult.IsSuccess || signInResult.Data?.User is null)
            {
                _logger.LogWarning(
                    "[POST /api/auth/login] Neon Auth sign-in rejected (HTTP {StatusCode}, Code={ErrorCode}, Message={ErrorMessage}, Origin={Origin})",
                    signInResult.StatusCode,
                    signInResult.ErrorCode,
                    signInResult.ErrorMessage,
                    origin);
                return JsonError("Invalid email address or password.", StatusCodes.Status401Unauthorized);
            }

            var user = signInResult.Data.User;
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
                _sessionCache.InvalidateRequest(HttpContext);
                _sessionCache.InvalidateUser(user.Id);
                try { await _neonAuth.SignOutAsync(HttpContext, ct); } catch { /* ignore */ }
                return JsonError(
                    "This account has been deactivated by an administrator.",
                    StatusCodes.Status403Forbidden);
            }

            _sessionCache.InvalidateRequest(HttpContext);
            return new JsonResult(new
            {
                message = "Signed in successfully.",
                user = new
                {
                    id = user.Id,
                    email = user.Email,
                    name = user.Name,
                    emailVerified = user.EmailVerified
                },
                profile
            })
            {
                StatusCode = StatusCodes.Status200OK
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[POST /api/auth/login] Unexpected error");
            return JsonError("Authentication service is currently unavailable.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// POST /api/auth/logout
    /// FR-02
    /// </summary>
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        try
        {
            _sessionCache.InvalidateRequest(HttpContext);
            var result = await _neonAuth.SignOutAsync(HttpContext, ct);
            if (!result.IsSuccess)
            {
                return JsonError(result.ErrorMessage ?? "Failed to sign out.", StatusCodes.Status400BadRequest);
            }

            return new JsonResult(new
            {
                success = true,
                message = "Signed out successfully."
            })
            {
                StatusCode = StatusCodes.Status200OK
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[POST /api/auth/logout] Unexpected error");
            return JsonError("Unable to complete logout.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// GET /api/auth/session
    /// FR-02
    /// </summary>
    [HttpGet("session")]
    [RequireAuth]
    public IActionResult Session()
    {
        var auth = HttpContext.GetDevExAuth()!;
        return new JsonResult(new
        {
            authenticated = true,
            user = auth.User,
            session = auth.Session,
            profile = auth.Profile
        })
        {
            StatusCode = StatusCodes.Status200OK
        };
    }

    /// <summary>
    /// POST /api/auth/password-reset/request
    /// FR-02: Always returns generic 200 to prevent email enumeration.
    /// </summary>
    [HttpPost("password-reset/request")]
    public async Task<IActionResult> RequestPasswordReset(CancellationToken ct)
    {
        RequestPasswordResetRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<RequestPasswordResetRequest>(Request.Body, JsonOptions, ct);
        }
        catch (JsonException)
        {
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);
        }

        if (body is null)
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);

        var parsed = AuthValidation.ValidateRequestPasswordReset(body);
        if (!parsed.IsValid)
        {
            return JsonError("Validation failed.", StatusCodes.Status400BadRequest, new
            {
                fields = parsed.FieldErrors
            });
        }

        var (email, redirectTo) = parsed.Data;
        var origin = _neonAuth.ResolveOrigin(Request);
        var resolvedRedirect = redirectTo ?? $"{origin}/auth/reset-password";

        try
        {
            await _neonAuth.RequestPasswordResetAsync(HttpContext, email, resolvedRedirect, ct);
            return new JsonResult(new
            {
                message = "If an account exists for that email address, a password reset link has been sent."
            })
            {
                StatusCode = StatusCodes.Status200OK
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[POST /api/auth/password-reset/request] Unexpected error");
            return JsonError("Password reset service is currently unavailable.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// POST /api/auth/password-reset/confirm
    /// FR-02
    /// </summary>
    [HttpPost("password-reset/confirm")]
    public async Task<IActionResult> ConfirmPasswordReset(CancellationToken ct)
    {
        ConfirmPasswordResetRequest? body;
        try
        {
            body = await JsonSerializer.DeserializeAsync<ConfirmPasswordResetRequest>(Request.Body, JsonOptions, ct);
        }
        catch (JsonException)
        {
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);
        }

        if (body is null)
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);

        var parsed = AuthValidation.ValidateConfirmPasswordReset(body);
        if (!parsed.IsValid)
        {
            return JsonError("Validation failed.", StatusCodes.Status400BadRequest, new
            {
                fields = parsed.FieldErrors
            });
        }

        var (token, newPassword) = parsed.Data;

        try
        {
            var result = await _neonAuth.ResetPasswordAsync(HttpContext, token, newPassword, ct);
            if (!result.IsSuccess)
            {
                var status = result.StatusCode is >= 400 and < 600
                    ? result.StatusCode
                    : StatusCodes.Status400BadRequest;

                return JsonError(
                    result.ErrorMessage ?? "Invalid or expired password reset token.",
                    status);
            }

            return new JsonResult(new
            {
                message = "Password has been reset successfully. You may now sign in."
            })
            {
                StatusCode = StatusCodes.Status200OK
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[POST /api/auth/password-reset/confirm] Unexpected error");
            return JsonError("Password reset service is currently unavailable.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// Catch-all Neon Auth proxy (`/api/auth/{**path}`).
    /// Equivalent to Next.js `app/api/auth/[...path]/route.ts`.
    /// </summary>
    [AcceptVerbs("GET", "POST", "PUT", "DELETE", "PATCH")]
    [Route("{**path}")]
    public async Task Proxy(string path, CancellationToken ct)
    {
        if (!HttpMethods.IsGet(Request.Method))
        {
            _sessionCache.InvalidateRequest(HttpContext);
        }

        await _neonAuth.ProxyAsync(HttpContext, path, ct);
    }
}
