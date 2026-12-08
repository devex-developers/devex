namespace devex.Data.Entities;

public sealed class ScenarioEntity
{
    public Guid Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string RoleTrack { get; set; } = string.Empty;
    public DifficultyLevel DifficultyLevel { get; set; }
    public ScenarioSource SourceType { get; set; } = ScenarioSource.BuiltIn;
    public int XpReward { get; set; }
    public int EstimatedMinutes { get; set; }
    public List<string> RequiredSkills { get; set; } = [];
    public string CompanyContext { get; set; } = "{}";
    public string TeamContext { get; set; } = "{}";
    public string ProjectBrief { get; set; } = "{}";
    public string StarterFiles { get; set; } = "[]";
    public bool IsPublished { get; set; } = true;
    public Guid? CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public NeonAuthUser? Creator { get; set; }
}
