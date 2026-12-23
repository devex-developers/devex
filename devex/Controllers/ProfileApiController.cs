using System.Text.Json;
using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

[Route("api/profile")]
[RequireAuth]
public sealed class ProfileApiController : ControllerBase
{
    private readonly IDeveloperProfileService _profileService;
    private readonly AdminUserService _adminUserService;
    private readonly NeonAuthService _neonAuth;
    private readonly ILogger<ProfileApiController> _logger;

    public ProfileApiController(
        IDeveloperProfileService profileService,
        AdminUserService adminUserService,
        NeonAuthService neonAuth,
        ILogger<ProfileApiController> logger)
    {
        _profileService = profileService;
        _adminUserService = adminUserService;
        _neonAuth = neonAuth;
        _logger = logger;
    }

    private static IActionResult JsonError(string message, int statusCode, object? details = null)
    {
        object payload = details is not null
            ? new { error = message, details }
            : new { error = message };

        return new JsonResult(payload) { StatusCode = statusCode };
    }

    /// <summary>
    /// GET /api/profile
    /// FR-03: Returns the authenticated user's developer profile.
    /// </summary>
    [HttpGet]
    public IActionResult GetProfile()
    {
        var auth = HttpContext.GetDevExAuth()!;
        return new JsonResult(new
        {
            user = auth.User,
            profile = auth.Profile
        })
        {
            StatusCode = StatusCodes.Status200OK
        };
    }

    /// <summary>
    /// PATCH /api/profile
    /// FR-03: Customizes and updates the authenticated user's developer profile.
    /// </summary>
    [HttpPatch]
    public async Task<IActionResult> UpdateProfile(CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth()!;

        JsonDocument doc;
        try
        {
            doc = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct);
        }
        catch (JsonException)
        {
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);
        }

        using (doc)
        {
            var parsed = AuthValidation.ValidateProfilePatch(doc.RootElement);
            if (!parsed.IsValid || parsed.Data is null)
            {
                return JsonError("Validation failed.", StatusCodes.Status400BadRequest, new
                {
                    fields = parsed.FieldErrors
                });
            }

            var updates = parsed.Data;
            var userId = auth.User.Id;

            try
            {
                if (updates.HasUsername && !string.IsNullOrWhiteSpace(updates.Username))
                {
                    var available = await _profileService.IsUsernameAvailableAsync(updates.Username, userId, ct);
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

                var updatedProfile = await _profileService.UpdateDeveloperProfileAsync(userId, updates, ct);
                if (updatedProfile is null)
                {
                    return JsonError("Developer profile not found.", StatusCodes.Status404NotFound);
                }

                if (updates.HasDisplayName &&
                    !string.IsNullOrWhiteSpace(updates.DisplayName) &&
                    !string.Equals(updates.DisplayName, auth.User.Name, StringComparison.Ordinal))
                {
                    try
                    {
                        await _neonAuth.UpdateUserAsync(HttpContext, updates.DisplayName, ct);
                    }
                    catch (Exception syncEx)
                    {
                        _logger.LogWarning(syncEx, "[PATCH /api/profile] Failed to sync displayName to Neon Auth");
                    }
                }

                return new JsonResult(new
                {
                    message = "Developer profile updated successfully.",
                    profile = updatedProfile
                })
                {
                    StatusCode = StatusCodes.Status200OK
                };
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "[PATCH /api/profile] Unexpected error");
                return JsonError("Unable to update developer profile.", StatusCodes.Status500InternalServerError);
            }
        }
    }

    /// <summary>
    /// DELETE /api/profile
    /// FR-04: Permanently deletes the authenticated user's account and associated personal data.
    /// </summary>
    [HttpDelete]
    public async Task<IActionResult> DeleteAccount(CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth()!;
        string? password = null;

        if (Request.ContentLength is > 0)
        {
            try
            {
                using var doc = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct);
                if (doc.RootElement.ValueKind == JsonValueKind.Object &&
                    doc.RootElement.TryGetProperty("password", out var pwEl) &&
                    pwEl.ValueKind == JsonValueKind.String)
                {
                    password = pwEl.GetString();
                }
            }
            catch (JsonException)
            {
                return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);
            }
        }

        if (string.IsNullOrWhiteSpace(password))
        {
            return JsonError("Current password is required to delete your account.", StatusCodes.Status400BadRequest);
        }

        if (Guid.TryParse(auth.User.Id, out var userGuid)
            && await _adminUserService.IsLastActiveAdminAsync(userGuid, ct))
        {
            return JsonError(
                "You cannot delete the last active administrator account. Promote another administrator first.",
                StatusCodes.Status400BadRequest);
        }

        try
        {
            var origin = _neonAuth.ResolveOrigin(Request);
            var verifyResult = await _neonAuth.SignInEmailAsync(
                HttpContext,
                auth.User.Email,
                password,
                rememberMe: false,
                $"{origin}/profile",
                ct);

            if (!verifyResult.IsSuccess)
            {
                return JsonError("Incorrect password. Account deletion cancelled.", StatusCodes.Status401Unauthorized);
            }

            try
            {
                await _neonAuth.SignOutAsync(HttpContext, ct);
            }
            catch (Exception signOutEx)
            {
                _logger.LogWarning(signOutEx, "[DELETE /api/profile] Best-effort sign-out failed for user {UserId}", auth.User.Id);
            }

            var deleted = await _profileService.DeleteDeveloperProfileAsync(auth.User.Id, ct);
            if (!deleted)
            {
                return JsonError("Account record not found.", StatusCodes.Status404NotFound);
            }

            return new JsonResult(new
            {
                message = "Your account and personal data have been permanently deleted."
            })
            {
                StatusCode = StatusCodes.Status200OK
            };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "[DELETE /api/profile] Unexpected error for user {UserId}", auth.User.Id);
            return JsonError("Unable to delete account right now.", StatusCodes.Status500InternalServerError);
        }
    }
}
