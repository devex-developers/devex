using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// Content Management Studio MVC page (/content).
/// Restricted to Admin and Content Creator roles (Spec: FR-36, FR-38, R-01, R-02).
/// </summary>
[Route("content")]
[RequirePageRole(UserRoles.Admin, UserRoles.ContentCreator)]
public sealed class ContentController : Controller
{
    private readonly ContentManagementService _contentService;
    private readonly IRunnerSpecValidator _runnerValidator;

    public ContentController(
        ContentManagementService contentService,
        IRunnerSpecValidator runnerValidator)
    {
        _contentService = contentService;
        _runnerValidator = runnerValidator;
    }

    [HttpGet("")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth()!;
        var catalog = await _contentService.ListScenariosAsync(null, null, null, ct);
        var templates = ScenarioAuthoringTemplates.GetAll();
        var runnerSpec = _runnerValidator.GetEnvironmentSpec();

        var vm = new ContentStudioViewModel(
            catalog,
            templates,
            runnerSpec,
            auth.Profile.DisplayName,
            auth.Profile.Role);

        return View(vm);
    }
}
