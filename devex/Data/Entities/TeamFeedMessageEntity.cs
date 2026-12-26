namespace devex.Data.Entities;

public static class TeamFeedConstants
{
    public static class MessageKinds
    {
        public const string TeamUpdate = "team_update";
        public const string StatusReport = "status_report";
    }

    public static class PersonaRoles
    {
        public const string ProjectManager = "project_manager";
        public const string TechLead = "tech_lead";
        public const string QaTester = "qa_tester";
        public const string Teammate = "teammate";
        public const string Learner = "learner";
    }

    public static class StatusBadges
    {
        public const string OnTrack = "on_track";
        public const string Blocked = "blocked";
        public const string ReadyForReview = "ready_for_review";
    }
}

public sealed class TeamFeedMessageEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ScenarioId { get; set; }
    public Guid EnrollmentId { get; set; }
    public string MessageKind { get; set; } = TeamFeedConstants.MessageKinds.TeamUpdate;
    public string PersonaRole { get; set; } = TeamFeedConstants.PersonaRoles.ProjectManager;
    public string AuthorName { get; set; } = string.Empty;
    public string AuthorTitle { get; set; } = string.Empty;
    public string? TriggerType { get; set; }
    public string? DedupeKey { get; set; }
    public string? StatusBadge { get; set; }
    public string Body { get; set; } = string.Empty;
    public string? Blockers { get; set; }
    public string MetadataJson { get; set; } = "{}";
    public bool IsRead { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public NeonAuthUser? AuthUser { get; set; }
    public ScenarioEntity? Scenario { get; set; }
    public SimulationEnrollmentEntity? Enrollment { get; set; }
}
