namespace devex.Data.Entities;

public sealed class SimulationTaskEntity
{
    public Guid Id { get; set; }
    public Guid EnrollmentId { get; set; }
    public Guid UserId { get; set; }
    public Guid ScenarioId { get; set; }
    public string RequirementId { get; set; } = string.Empty;
    public string TaskKey { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string AcceptanceCriteria { get; set; } = "[]";
    public string Status { get; set; } = "todo";
    public string? SubStatus { get; set; }
    public string OwnerKind { get; set; } = "learner";
    public bool IsLearnerEligible { get; set; } = true;
    public string? AssigneePersonaId { get; set; }
    public string? AssigneeName { get; set; }
    public string? AssigneeTitle { get; set; }
    public string? AssigneeInitials { get; set; }
    public string? ScriptStage { get; set; }
    public int SortOrder { get; set; }
    public DateTimeOffset DueAt { get; set; }
    public DateTimeOffset AssignedAt { get; set; }
    public DateTimeOffset StatusChangedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public SimulationEnrollmentEntity? Enrollment { get; set; }
    public NeonAuthUser? AuthUser { get; set; }
    public ScenarioEntity? Scenario { get; set; }
}
