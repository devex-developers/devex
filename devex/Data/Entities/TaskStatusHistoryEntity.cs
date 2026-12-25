namespace devex.Data.Entities;

public sealed class TaskStatusHistoryEntity
{
    public Guid Id { get; set; }
    public Guid TaskId { get; set; }
    public Guid UserId { get; set; }
    public string? FromStatus { get; set; }
    public string ToStatus { get; set; } = "todo";
    public string? SubStatus { get; set; }
    public string ChangeSource { get; set; } = "manual";
    public string? ActorName { get; set; }
    public string? ActorRole { get; set; }
    public DateTimeOffset ChangedAt { get; set; }
    public string? Note { get; set; }

    public SimulationTaskEntity? Task { get; set; }
    public NeonAuthUser? AuthUser { get; set; }
}
