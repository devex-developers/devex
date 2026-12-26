using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace devex.Controllers;

/// <summary>
/// Administrator User Management API (/api/admin/users).
/// Enforces Admin-only RBAC (FR-38), antiforgery CSRF validation on all mutations,
/// no-store cache headers, and rate limiting.
/// </summary>
[ApiController]
[Route("api/admin/users")]
[RequireAuth(UserRoles.Admin)]
[AutoValidateAntiforgeryToken]
[EnableRateLimiting("admin-api")]
[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
public sealed class AdminUsersApiController : ControllerBase
{
    private readonly AdminUserService _adminUserService;

    public AdminUsersApiController(AdminUserService adminUserService)
    {
        _adminUserService = adminUserService;
    }

    private void ApplySecurityHeaders() => RequirePageRoleAttribute.ApplySecurityHeaders(Response);

    private bool TryGetActorId(out Guid actorId) =>
        Guid.TryParse(HttpContext.GetDevExAuth()?.User.Id, out actorId);

    private string? ResolveClientIp() =>
        HttpContext.Connection.RemoteIpAddress?.ToString();

    [HttpGet]
    public async Task<IActionResult> ListUsers(
        [FromQuery(Name = "q")] string? query,
        [FromQuery] string? role,
        [FromQuery] string? status,
        [FromQuery] int page = 1,
        [FromQuery] int pageSize = 25,
        CancellationToken ct = default)
    {
        ApplySecurityHeaders();
        var result = await _adminUserService.ListUsersAsync(query, role, status, page, pageSize, ct);
        return Ok(result);
    }

    [HttpGet("{userId:guid}")]
    public async Task<IActionResult> GetUser(Guid userId, CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        var detail = await _adminUserService.GetUserDetailAsync(userId, actorId, ct);
        if (detail is null)
        {
            return NotFound(new { error = "User account not found." });
        }

        return Ok(new { user = detail });
    }

    [HttpPatch("{userId:guid}/status")]
    public async Task<IActionResult> UpdateStatus(
        Guid userId,
        [FromBody] UpdateUserStatusRequest? request,
        CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        if (request is null)
        {
            return BadRequest(new { error = "Request body is required." });
        }

        try
        {
            var updated = await _adminUserService.SetUserActiveStatusAsync(
                actorId,
                userId,
                request.IsActive,
                request.Reason,
                ResolveClientIp(),
                ct);

            return Ok(new
            {
                message = updated.IsActive ? "User account reactivated." : "User account deactivated.",
                user = updated
            });
        }
        catch (AdminActionException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
    }

    [HttpPatch("{userId:guid}/role")]
    public async Task<IActionResult> UpdateRole(
        Guid userId,
        [FromBody] UpdateUserRoleRequest? request,
        CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        if (request is null || string.IsNullOrWhiteSpace(request.Role))
        {
            return BadRequest(new { error = "Role is required." });
        }

        try
        {
            var updated = await _adminUserService.UpdateUserRoleAsync(
                actorId,
                userId,
                request.Role,
                ResolveClientIp(),
                ct);

            return Ok(new
            {
                message = "User role updated.",
                user = updated
            });
        }
        catch (AdminActionException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
    }

    [HttpPatch("{userId:guid}")]
    public async Task<IActionResult> UpdateAccount(
        Guid userId,
        [FromBody] UpdateUserAccountRequest? request,
        CancellationToken ct)
    {
        ApplySecurityHeaders();
        if (!TryGetActorId(out var actorId))
        {
            return Unauthorized(new { error = "Invalid authenticated user identifier." });
        }

        if (request is null)
        {
            return BadRequest(new { error = "Request body is required." });
        }

        try
        {
            var updated = await _adminUserService.UpdateUserAccountAsync(
                actorId,
                userId,
                request,
                ResolveClientIp(),
                ct);

            return Ok(new
            {
                message = "User account updated.",
                user = updated
            });
        }
        catch (AdminActionException ex)
        {
            return StatusCode(ex.StatusCode, new { error = ex.Message });
        }
    }
}
