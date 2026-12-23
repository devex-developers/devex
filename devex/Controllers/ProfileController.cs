using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// /profile page. ProtectedRoutesMiddleware already redirects signed-out visitors and
/// stores the authenticated context, so we read it here and handle server-side PRG updates.
/// </summary>
[Route("profile")]
public sealed class ProfileController : Controller
{
    private readonly IDeveloperProfileService _profileService;

    public ProfileController(IDeveloperProfileService profileService)
    {
        _profileService = profileService;
    }

    [HttpGet("")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Index()
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fprofile");
        }

        var statusMessage = TempData?["ProfileStatus"] as string;
        return View(ProfilePageViewModel.FromAuthenticatedContext(auth, statusMessage: statusMessage));
    }

    [HttpPost("")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Update(
        [Bind(Prefix = "Form")] ProfileEditViewModel form,
        CancellationToken ct = default)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fprofile");
        }

        if (form.Skills.Count == 0 && auth.Profile.Skills.Count > 0)
        {
            form.Skills = [.. auth.Profile.Skills];
        }

        if (!ExperienceLevels.IsValid(form.ExperienceLevel))
        {
            ModelState.AddModelError(
                "Form.ExperienceLevel",
                $"Experience level must be one of: {string.Join(", ", ExperienceLevels.All)}.");
        }

        var normalizedDisplayName = form.DisplayName?.Trim() ?? string.Empty;
        var normalizedUsername = string.IsNullOrWhiteSpace(form.Username) ? null : form.Username.Trim();
        var normalizedBio = string.IsNullOrWhiteSpace(form.Bio) ? null : form.Bio.Trim();
        var normalizedSchool = string.IsNullOrWhiteSpace(form.SchoolOrOrganization) ? null : form.SchoolOrOrganization.Trim();
        var normalizedGithub = string.IsNullOrWhiteSpace(form.GithubUrl) ? null : form.GithubUrl.Trim();
        var normalizedPortfolio = string.IsNullOrWhiteSpace(form.PortfolioUrl) ? null : form.PortfolioUrl.Trim();

        if (!ModelState.IsValid)
        {
            return View(nameof(Index), ProfilePageViewModel.FromAuthenticatedContext(auth, formOverride: form));
        }

        if (normalizedUsername is not null)
        {
            var available = await _profileService.IsUsernameAvailableAsync(
                normalizedUsername,
                excludeUserId: auth.User.Id,
                ct: ct);

            if (!available)
            {
                ModelState.AddModelError("Form.Username", "That username is already taken.");
                return View(nameof(Index), ProfilePageViewModel.FromAuthenticatedContext(auth, formOverride: form));
            }
        }

        var updates = new UpdateDeveloperProfileInput
        {
            HasDisplayName = true,
            DisplayName = normalizedDisplayName,
            HasUsername = true,
            Username = normalizedUsername,
            HasBio = true,
            Bio = normalizedBio,
            HasExperienceLevel = true,
            ExperienceLevel = form.ExperienceLevel,
            HasSchoolOrOrganization = true,
            SchoolOrOrganization = normalizedSchool,
            HasGithubUrl = true,
            GithubUrl = normalizedGithub,
            HasPortfolioUrl = true,
            PortfolioUrl = normalizedPortfolio
        };

        await _profileService.UpdateDeveloperProfileAsync(auth.User.Id, updates, ct);

        if (TempData is not null)
        {
            TempData["ProfileStatus"] = "Profile saved.";
        }

        return RedirectToAction(nameof(Index));
    }
}
