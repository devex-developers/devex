namespace devex.Data.Entities;

public sealed class SimulationEnrollmentEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ScenarioId { get; set; }
    public EnrollmentStatus Status { get; set; } = EnrollmentStatus.Active;
    public DateTimeOffset StartedAt { get; set; }
    public DateTimeOffset? PausedAt { get; set; }
    public DateTimeOffset? ResumedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
    public DateTimeOffset? DroppedAt { get; set; }
    public int ElapsedSeconds { get; set; }
    public int PauseCount { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public NeonAuthUser? AuthUser { get; set; }
    public ScenarioEntity? Scenario { get; set; }
}
