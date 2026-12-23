namespace devex.Data.Entities;

public static class PullRequestConstants
{
    public static class Statuses
    {
        public const string ChangesRequested = "changes_requested";
        public const string Approved = "approved";
        public const string Merged = "merged";
    }

    public static class CommentKinds
    {
        public const string ReviewSummary = "review_summary";
        public const string Inline = "inline";
        public const string Reply = "reply";
    }

    public static class Verdicts
    {
        public const string Approved = "approved";
        public const string ChangesRequested = "changes_requested";
        public const string Commented = "commented";
    }

    public static class Severities
    {
        public const string Blocking = "blocking";
        public const string Suggestion = "suggestion";
        public const string Praise = "praise";
    }

    public static class AuthorRoles
    {
        public const string TechLead = "tech_lead";
        public const string QaTester = "qa_tester";
        public const string ProjectManager = "project_manager";
        public const string Teammate = "teammate";
        public const string Learner = "learner";
    }
}

public sealed class SimulatedPullRequestEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ScenarioId { get; set; }
    public Guid? EnrollmentId { get; set; }
    public Guid HeadSubmissionId { get; set; }
    public int PrNumber { get; set; } = 1;
    public string SourceBranch { get; set; } = string.Empty;
    public string TargetBranch { get; set; } = "main";
    public string Title { get; set; } = string.Empty;
    public string? Description { get; set; }
    public string Status { get; set; } = PullRequestConstants.Statuses.ChangesRequested;
    public int PushCount { get; set; } = 1;
    public DateTimeOffset? MergedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public NeonAuthUser? AuthUser { get; set; }
    public ScenarioEntity? Scenario { get; set; }
    public SimulationEnrollmentEntity? Enrollment { get; set; }
    public TaskSubmissionEntity? HeadSubmission { get; set; }
}
