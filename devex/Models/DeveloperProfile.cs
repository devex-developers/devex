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
