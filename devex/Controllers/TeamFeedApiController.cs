using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Authenticated REST API for reading team updates, posting learner status reports,
/// and managing unread notification state on the Dashboard Team Collaboration Hub
/// </summary>
[ApiController]
[Route("api/team-feed")]
[RequireAuth]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class TeamFeedApiController : ControllerBase
{
    private readonly TeamFeedService _teamFeed;
    private readonly ILogger<TeamFeedApiController> _logger;

    public TeamFeedApiController(TeamFeedService teamFeed, ILogger<TeamFeedApiController> logger)
    {
        _teamFeed = teamFeed;
        _logger = logger;
    }

    private static bool TryGetUserGuid(HttpContext httpContext, out Guid userId)
    {
        var raw = httpContext.GetDevExAuth()?.User.Id;
        return Guid.TryParse(raw, out userId);
    }

    [HttpGet("unread-count")]
    public async Task<IActionResult> GetUnreadCount(CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var unreadCount = await _teamFeed.GetUnreadCountAsync(userId, ct);
            return Ok(new { unreadCount });
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to compute unread team update count for user {UserId}.", userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load unread count." });
        }
    }

    [HttpGet]
    public async Task<IActionResult> GetHub(
        [FromQuery] string? scenario,
        [FromQuery] string? persona,
        [FromQuery] bool unreadOnly = false,
        CancellationToken ct = default)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var hub = await _teamFeed.GetDashboardHubAsync(userId, scenario, persona, unreadOnly, ct);
            return Ok(hub);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load team feed hub for user {UserId}.", userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load team feed." });
        }
    }

    [HttpGet("{code}")]
    public async Task<IActionResult> GetChannel(
        string code,
        [FromQuery] string? persona,
        [FromQuery] bool unreadOnly = false,
        CancellationToken ct = default)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var channel = await _teamFeed.GetChannelFeedAsync(userId, code, persona, unreadOnly, ct);
            if (channel is null)
            {
                return NotFound(new { error = "Team channel not found." });
            }

            return Ok(channel);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to load team channel {ScenarioCode} for user {UserId}.", code, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Failed to load team channel." });
        }
    }

    [HttpPost("{code}/status-reports")]
    [RequireAuth(UserRoles.Learner)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PostStatusReport(
        string code,
        [FromBody] CreateStatusReportRequest? request,
        CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        var auth = HttpContext.GetDevExAuth()!;
        try
        {
            var result = await _teamFeed.PostStatusReportAsync(userId, auth.Profile.DisplayName, code, request, ct);
            if (!result.Ok)
            {
                if (result.FieldErrors is { Count: > 0 })
                {
                    return StatusCode(result.StatusCode, new
                    {
                        error = result.Error,
                        details = new { fields = result.FieldErrors }
                    });
                }

                return StatusCode(result.StatusCode, new { error = result.Error });
            }

            return StatusCode(result.StatusCode, result.Data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to post status report in {ScenarioCode} for user {UserId}.", code, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Unable to post status report right now." });
        }
    }

    [HttpPost("{code}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkChannelRead(string code, CancellationToken ct)
    {
        if (!TryGetUserGuid(HttpContext, out var userId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        try
        {
            var result = await _teamFeed.MarkChannelReadAsync(userId, code, ct);
            if (!result.Ok)
            {
                return StatusCode(result.StatusCode, new { error = result.Error });
            }

            return Ok(result.Data);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Failed to mark channel {ScenarioCode} read for user {UserId}.", code, userId);
            return StatusCode(StatusCodes.Status500InternalServerError, new { error = "Unable to update read status right now." });
        }
    }
}
