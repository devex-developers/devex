namespace devex.Data.Entities;

public sealed class WorkspaceCodeDraftEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ScenarioId { get; set; }
    public string FilePath { get; set; } = string.Empty;
    public string CodeContent { get; set; } = string.Empty;
    public string Language { get; set; } = "csharp";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public NeonAuthUser? AuthUser { get; set; }
    public ScenarioEntity? Scenario { get; set; }
}
