namespace devex.Data.Entities;

public sealed class DeveloperProfileEntity
{
    public Guid UserId { get; set; }
    public UserRole Role { get; set; } = UserRole.Learner;
    public string DisplayName { get; set; } = string.Empty;
    public string? Username { get; set; }
    public string? Bio { get; set; }
    public ExperienceLevel ExperienceLevel { get; set; } = ExperienceLevel.Student;
    public string? SchoolOrOrganization { get; set; }
    public string? GithubUrl { get; set; }
    public string? PortfolioUrl { get; set; }
    public List<string> Skills { get; set; } = ["C#", ".NET"];
    public bool IsActive { get; set; } = true;
    public DateTimeOffset? DeactivatedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public NeonAuthUser? AuthUser { get; set; }
}
