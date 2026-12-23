using System.ComponentModel.DataAnnotations;

namespace devex.Models;

public sealed class DeveloperProfile
{
    public required string UserId { get; init; }
    public required string Role { get; init; }
    public required string DisplayName { get; init; }
    public string? Username { get; init; }
    public string? Bio { get; init; }
    public required string ExperienceLevel { get; init; }
    public string? SchoolOrOrganization { get; init; }
    public string? GithubUrl { get; init; }
    public string? PortfolioUrl { get; init; }
    public required List<string> Skills { get; init; }
    public bool IsActive { get; init; }
    public string? DeactivatedAt { get; init; }
    public required string CreatedAt { get; init; }
    public required string UpdatedAt { get; init; }
}

public sealed class ProfileEditViewModel
{
    [Required(ErrorMessage = "Display name is required.")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "Display name must be between 2 and 80 characters.")]
    [Display(Name = "Display name")]
    public string DisplayName { get; set; } = string.Empty;

    [StringLength(30, MinimumLength = 3, ErrorMessage = "Username must be between 3 and 30 characters.")]
    [RegularExpression("^[a-zA-Z0-9_-]+$", ErrorMessage = "Username may only contain letters, numbers, underscores, and hyphens.")]
    [Display(Name = "Username")]
    public string? Username { get; set; }

    [StringLength(500, ErrorMessage = "Bio must be at most 500 characters.")]
    [Display(Name = "Bio")]
    public string? Bio { get; set; }

    [Required(ErrorMessage = "Please select an experience level.")]
    [Display(Name = "I am a")]
    public string ExperienceLevel { get; set; } = ExperienceLevels.Student;

    [StringLength(120, ErrorMessage = "School or organization must be at most 120 characters.")]
    [Display(Name = "School or organization")]
    public string? SchoolOrOrganization { get; set; }

    [Url(ErrorMessage = "Must be a valid URL starting with http:// or https://.")]
    [Display(Name = "GitHub URL")]
    public string? GithubUrl { get; set; }

    [Url(ErrorMessage = "Must be a valid URL starting with http:// or https://.")]
    [Display(Name = "Portfolio URL")]
    public string? PortfolioUrl { get; set; }

    public List<string> Skills { get; set; } = [];
}

public sealed class ProfilePageViewModel
{
    public required AuthenticatedContext Auth { get; init; }
    public required ProfileEditViewModel Form { get; init; }
    public string? StatusMessage { get; init; }

    public static ProfilePageViewModel FromAuthenticatedContext(
        AuthenticatedContext auth,
        ProfileEditViewModel? formOverride = null,
        string? statusMessage = null)
    {
        var p = auth.Profile;
        return new ProfilePageViewModel
        {
            Auth = auth,
            StatusMessage = statusMessage,
            Form = formOverride ?? new ProfileEditViewModel
            {
                DisplayName = p.DisplayName,
                Username = p.Username,
                Bio = p.Bio,
                ExperienceLevel = p.ExperienceLevel,
                SchoolOrOrganization = p.SchoolOrOrganization,
                GithubUrl = p.GithubUrl,
                PortfolioUrl = p.PortfolioUrl,
                Skills = [.. p.Skills]
            }
        };
    }
}

public sealed class CreateDeveloperProfileInput
{
    public required string UserId { get; init; }
    public required string DisplayName { get; init; }
    public string? Username { get; init; }
    public string? Bio { get; init; }
    public string? ExperienceLevel { get; init; }
    public string? SchoolOrOrganization { get; init; }
    public string? GithubUrl { get; init; }
    public string? PortfolioUrl { get; init; }
    public List<string>? Skills { get; init; }
}

public sealed class UpdateDeveloperProfileInput
{
    public bool HasDisplayName { get; init; }
    public string? DisplayName { get; init; }

    public bool HasUsername { get; init; }
    public string? Username { get; init; }

    public bool HasBio { get; init; }
    public string? Bio { get; init; }

    public bool HasExperienceLevel { get; init; }
    public string? ExperienceLevel { get; init; }

    public bool HasSchoolOrOrganization { get; init; }
    public string? SchoolOrOrganization { get; init; }

    public bool HasGithubUrl { get; init; }
    public string? GithubUrl { get; init; }

    public bool HasPortfolioUrl { get; init; }
    public string? PortfolioUrl { get; init; }

    public bool HasSkills { get; init; }
    public List<string>? Skills { get; init; }

    public bool HasAnyField =>
        HasDisplayName ||
        HasUsername ||
        HasBio ||
        HasExperienceLevel ||
        HasSchoolOrOrganization ||
        HasGithubUrl ||
        HasPortfolioUrl ||
        HasSkills;
}
