namespace devex.Data.Entities;

public static class TaskSubmissionConstants
{
    public static class Statuses
    {
        public const string Passed = "passed";
        public const string NeedsRevision = "needs_revision";
        public const string CompileError = "compile_error";
        public const string RuntimeError = "runtime_error";
    }

    public static class Ratings
    {
        public const string Excellent = "Excellent";
        public const string Strong = "Strong";
        public const string NeedsRevision = "Needs Revision";
        public const string Incomplete = "Incomplete";
        public const string BuildFailed = "Build Failed";
    }
}

public sealed class TaskSubmissionEntity
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid ScenarioId { get; set; }
    public Guid? EnrollmentId { get; set; }
    public int AttemptNumber { get; set; }
    public Guid? ParentSubmissionId { get; set; }
    public string? RevisionNote { get; set; }
    public string Status { get; set; } = TaskSubmissionConstants.Statuses.NeedsRevision;
    public int Score { get; set; }
    public string Rating { get; set; } = TaskSubmissionConstants.Ratings.NeedsRevision;
    public bool Compiled { get; set; }
    public bool TimedOut { get; set; }
    public bool MemoryExceeded { get; set; }
    public int PassedTests { get; set; }
    public int TotalTests { get; set; }
    public long CompileMs { get; set; }
    public long ExecutionMs { get; set; }
    public string CodeSnapshotJson { get; set; } = "[]";
    public string FeedbackJson { get; set; } = "{}";
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    public NeonAuthUser? AuthUser { get; set; }
    public ScenarioEntity? Scenario { get; set; }
    public SimulationEnrollmentEntity? Enrollment { get; set; }
    public TaskSubmissionEntity? ParentSubmission { get; set; }
}
