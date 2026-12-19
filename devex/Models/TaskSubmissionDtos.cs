namespace devex.Models;

public sealed record SubmitTaskRequest(
    IReadOnlyList<CodeFileInput>? Files,
    string? RevisionNote = null,
    Guid? ParentSubmissionId = null);

public sealed record SubmissionCodeFileDto(
    string Path,
    string Content,
    string Language);

public sealed record SubmissionCriterionDto(
    string Id,
    string Label,
    int EarnedPoints,
    int MaxPoints,
    string Status,
    string Detail);

public sealed record SubmissionQualityCheckDto(
    string Severity,
    string Rule,
    string Message,
    string? FilePath = null,
    int? Line = null);

public sealed record SubmissionFeedbackLogDto(
    string Summary,
    IReadOnlyList<SubmissionCriterionDto> Criteria,
    IReadOnlyList<TestCaseResultDto> Tests,
    IReadOnlyList<CompilerDiagnosticDto> Diagnostics,
    IReadOnlyList<SubmissionQualityCheckDto> QualityChecks,
    IReadOnlyList<string> Improvements,
    string Stdout,
    string Stderr);

public sealed record TaskSubmissionSummaryDto(
    Guid Id,
    int AttemptNumber,
    Guid? ParentSubmissionId,
    string? RevisionNote,
    string Status,
    int Score,
    int? ScoreDelta,
    string Rating,
    bool Compiled,
    bool TimedOut,
    bool MemoryExceeded,
    int PassedTests,
    int TotalTests,
    long CompileMs,
    long ExecutionMs,
    int FileCount,
    string FeedbackSummary,
    DateTimeOffset CreatedAt);

public sealed record TaskSubmissionDetailDto(
    Guid Id,
    Guid ScenarioId,
    string ScenarioCode,
    int AttemptNumber,
    Guid? ParentSubmissionId,
    string? RevisionNote,
    string Status,
    int Score,
    int? ScoreDelta,
    string Rating,
    bool Compiled,
    bool TimedOut,
    bool MemoryExceeded,
    int PassedTests,
    int TotalTests,
    long CompileMs,
    long ExecutionMs,
    IReadOnlyList<SubmissionCodeFileDto> CodeSnapshot,
    SubmissionFeedbackLogDto Feedback,
    DateTimeOffset CreatedAt);

public sealed record TaskSubmissionHistoryResponse(
    Guid ScenarioId,
    string ScenarioCode,
    int TotalAttempts,
    int? BestScore,
    int? LatestScore,
    string? LatestStatus,
    bool HasPassed,
    IReadOnlyList<TaskSubmissionSummaryDto> Submissions);

public sealed record SubmitTaskResponse(
    TaskSubmissionDetailDto Submission,
    TaskSubmissionHistoryResponse History,
    TeamUpdateNotificationDto? TeamUpdate = null);

public sealed record RestoreSubmissionResponse(
    bool Restored,
    Guid SubmissionId,
    int AttemptNumber,
    string ScenarioCode,
    IReadOnlyList<SubmissionCodeFileDto> Files,
    DateTimeOffset UpdatedAt);
