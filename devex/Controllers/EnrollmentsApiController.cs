using System.Text.Json;
using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

[Route("api/enrollments")]
public sealed class EnrollmentsApiController : ControllerBase
{
    private readonly IEnrollmentService _enrollmentService;
    private readonly ILogger<EnrollmentsApiController> _logger;

    public EnrollmentsApiController(
        IEnrollmentService enrollmentService,
        ILogger<EnrollmentsApiController> logger)
    {
        _enrollmentService = enrollmentService;
        _logger = logger;
    }

    private static IActionResult JsonError(string message, int statusCode, object? details = null)
    {
        object payload = details is not null
            ? new { error = message, details }
            : new { error = message };

        return new JsonResult(payload) { StatusCode = statusCode };
    }

    private static bool TryGetUserGuid(HttpContext httpContext, out Guid userId)
    {
        var raw = httpContext.GetDevExAuth()?.User.Id;
        return Guid.TryParse(raw, out userId);
    }

    /// <summary>
    /// GET /api/enrollments?status=active|paused|completed
    /// FR-07: Lists the authenticated user's simulation enrollments and state counts.
    /// </summary>
    [HttpGet]
    [RequireAuth]
    public async Task<IActionResult> ListEnrollments([FromQuery] string? status, CancellationToken ct)
    {
        if (!EnrollmentService.TryParseStatusFilter(status, out var parsedStatus))
        {
            return JsonError("Invalid filter parameters.", StatusCodes.Status400BadRequest, new
            {
                fields = new Dictionary<string, string[]>
                {
                    ["status"] = ["Status must be one of: active, paused, completed, dropped."]
                }
            });
        }

        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return JsonError("Invalid authenticated user identifier.", StatusCodes.Status401Unauthorized);
        }

        try
        {
            var result = await _enrollmentService.ListForUserAsync(userId, parsedStatus, ct);
            return new JsonResult(result) { StatusCode = StatusCodes.Status200OK };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to list enrollments for user {UserId}.", userId);
            return JsonError("Failed to load enrollments.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// GET /api/enrollments/{idOrCode}
    /// FR-07: Gets a single enrollment by enrollment UUID, scenario UUID, or scenario code.
    /// </summary>
    [HttpGet("{idOrCode}")]
    [RequireAuth]
    public async Task<IActionResult> GetEnrollment(string idOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return JsonError("Invalid authenticated user identifier.", StatusCodes.Status401Unauthorized);
        }

        try
        {
            var enrollment = await _enrollmentService.GetForUserAsync(userId, idOrCode, ct);
            if (enrollment is null)
            {
                return JsonError("Enrollment not found.", StatusCodes.Status404NotFound);
            }

            return new JsonResult(new { enrollment }) { StatusCode = StatusCodes.Status200OK };
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load enrollment {IdOrCode} for user {UserId}.", idOrCode, userId);
            return JsonError("Failed to load enrollment.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// POST /api/enrollments
    /// FR-07: Enrolls the authenticated learner in a scenario and starts it in the active state.
    /// Accepts JSON body: { "scenarioId": "<uuid>" } or { "scenarioCode": "DEVEX-01" }.
    /// </summary>
    [HttpPost]
    [RequireAuth(UserRoles.Learner)]
    public async Task<IActionResult> Enroll(CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return JsonError("Invalid authenticated user identifier.", StatusCodes.Status401Unauthorized);
        }

        string? scenarioIdOrCode = null;

        try
        {
            using var doc = await JsonDocument.ParseAsync(Request.Body, cancellationToken: ct);
            if (doc.RootElement.ValueKind == JsonValueKind.Object)
            {
                if (doc.RootElement.TryGetProperty("scenarioId", out var idEl) && idEl.ValueKind == JsonValueKind.String)
                {
                    scenarioIdOrCode = idEl.GetString();
                }
                else if (doc.RootElement.TryGetProperty("scenarioCode", out var codeEl) && codeEl.ValueKind == JsonValueKind.String)
                {
                    scenarioIdOrCode = codeEl.GetString();
                }
            }
        }
        catch (JsonException)
        {
            return JsonError("Invalid JSON request body.", StatusCodes.Status400BadRequest);
        }

        if (string.IsNullOrWhiteSpace(scenarioIdOrCode))
        {
            return JsonError("Validation failed.", StatusCodes.Status400BadRequest, new
            {
                fields = new Dictionary<string, string[]>
                {
                    ["scenarioCode"] = ["A valid scenarioId or scenarioCode is required."]
                }
            });
        }

        try
        {
            var result = await _enrollmentService.EnrollAndStartAsync(userId, scenarioIdOrCode, ct);
            return ToActionResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to enroll user {UserId} in scenario {Scenario}.", userId, scenarioIdOrCode);
            return JsonError("Unable to enroll in scenario right now.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// POST /api/enrollments/{idOrCode}/pause
    /// FR-07: Transitions an active simulation enrollment to the paused state.
    /// </summary>
    [HttpPost("{idOrCode}/pause")]
    [RequireAuth(UserRoles.Learner)]
    public async Task<IActionResult> Pause(string idOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return JsonError("Invalid authenticated user identifier.", StatusCodes.Status401Unauthorized);
        }

        try
        {
            var result = await _enrollmentService.PauseAsync(userId, idOrCode, ct);
            return ToActionResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to pause enrollment {IdOrCode} for user {UserId}.", idOrCode, userId);
            return JsonError("Unable to pause simulation right now.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// POST /api/enrollments/{idOrCode}/resume
    /// FR-07: Transitions a paused simulation enrollment back to the active state.
    /// </summary>
    [HttpPost("{idOrCode}/resume")]
    [RequireAuth(UserRoles.Learner)]
    public async Task<IActionResult> Resume(string idOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return JsonError("Invalid authenticated user identifier.", StatusCodes.Status401Unauthorized);
        }

        try
        {
            var result = await _enrollmentService.ResumeAsync(userId, idOrCode, ct);
            return ToActionResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to resume enrollment {IdOrCode} for user {UserId}.", idOrCode, userId);
            return JsonError("Unable to resume simulation right now.", StatusCodes.Status500InternalServerError);
        }
    }

    /// <summary>
    /// POST /api/enrollments/{idOrCode}/drop
    /// Transitions an active or paused simulation enrollment to the dropped state.
    /// </summary>
    [HttpPost("{idOrCode}/drop")]
    [RequireAuth(UserRoles.Learner)]
    public async Task<IActionResult> Drop(string idOrCode, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return JsonError("Invalid authenticated user identifier.", StatusCodes.Status401Unauthorized);
        }

        try
        {
            var result = await _enrollmentService.DropAsync(userId, idOrCode, ct);
            return ToActionResult(result);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to drop enrollment {IdOrCode} for user {UserId}.", idOrCode, userId);
            return JsonError("Unable to drop simulation right now.", StatusCodes.Status500InternalServerError);
        }
    }

    private static IActionResult ToActionResult(EnrollmentActionResult result)
    {
        if (!result.Ok)
        {
            object errorPayload = result.Enrollment is not null
                ? new { error = result.Error, enrollment = result.Enrollment }
                : new { error = result.Error };

            return new JsonResult(errorPayload) { StatusCode = result.StatusCode };
        }

        return new JsonResult(new
        {
            message = result.Message,
            enrollment = result.Enrollment
        })
        {
            StatusCode = result.StatusCode
        };
    }
}
