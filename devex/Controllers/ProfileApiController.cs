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
    private readonly DeveloperProfileService _profileService;
    private readonly NeonAuthService _neonAuth;
    private readonly ILogger<ProfileApiController> _logger;

    public ProfileApiController(
        DeveloperProfileService profileService,
        NeonAuthService neonAuth,
        ILogger<ProfileApiController> logger)
    {
        _profileService = profileService;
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
}
