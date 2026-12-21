using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Admin User Directory MVC page (/admin). Restricted strictly to Admin role (Spec: FR-37, FR-38).
/// </summary>
[Route("admin")]
[RequirePageRole(UserRoles.Admin)]
public sealed class AdminController : Controller
{
    private readonly AdminUserService _adminUserService;

    public AdminController(AdminUserService adminUserService)
    {
        _adminUserService = adminUserService;
    }

    [HttpGet("")]
    [HttpGet("users")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth()!;
        var initial = await _adminUserService.ListUsersAsync(
            query: null,
            roleFilter: null,
            statusFilter: null,
            page: 1,
            pageSize: 25,
            ct: ct);

        var vm = new AdminUsersViewModel(initial, auth.Profile.DisplayName, auth.User.Id);
        return View(vm);
    }
}
