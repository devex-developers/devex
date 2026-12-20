namespace devex.Models;

public sealed record LearnerProgressOverviewDto(
    int ActiveCount,
    int PausedCount,
    int InProgressCount,
    int CompletedCount,
    int TotalPublishedScenarios,
    int CompletionRatePercent,
    int EarnedXp,
    int TotalPossibleXp,
    int TotalSubmissions,
    int PassedSubmissions,
    double? CompletedAverageScore,
    double? OverallAverageScore,
    int? HighestScore,
    int TotalElapsedSeconds);

public sealed record LearnerSimulationProgressItemDto(
    Guid EnrollmentId,
    Guid ScenarioId,
    string ScenarioCode,
    string ScenarioTitle,
    string TicketId,
    string CompanyName,
    string SquadName,
    string RoleTrack,
    string DifficultyLevel,
    int XpReward,
    int EstimatedMinutes,
    IReadOnlyList<string> RequiredSkills,
    string EnrollmentStatus,
    DateTimeOffset StartedAt,
    DateTimeOffset? PausedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset LastActivityAt,
    int ElapsedSeconds,
    int PauseCount,
    bool HasSavedDraft,
    DateTimeOffset? LastDraftSavedAt,
    int AttemptCount,
    int? BestScore,
    int? LatestScore,
    string? LatestRating,
    string? LatestSubmissionStatus,
    int LatestPassedTests,
    int LatestTotalTests,
    DateTimeOffset? LastSubmittedAt,
    string? PullRequestStatus,
    int? PullRequestNumber,
    int PullRequestPushCount,
    DateTimeOffset? PullRequestMergedAt,
    int ProgressPercent,
    string CurrentStageLabel);

public sealed record LearnerProgressDashboardDto(
    LearnerProgressOverviewDto Overview,
    IReadOnlyList<LearnerSimulationProgressItemDto> InProgressSimulations,
    IReadOnlyList<LearnerSimulationProgressItemDto> CompletedSimulations);

public sealed record PullRequestResultSummaryDto(
    Guid Id,
    int PrNumber,
    string Title,
    string? Description,
    string SourceBranch,
    string TargetBranch,
    string Status,
    int PushCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset? MergedAt,
    int ReviewerCommentCount,
    int LearnerReplyCount,
    IReadOnlyList<PullRequestCommentDto> Comments);

public sealed record CompletedSimulationResultDto(
    LearnerSimulationProgressItemDto Simulation,
    string CompanyIndustry,
    string CompanyLocation,
    string SprintGoal,
    int TotalAttempts,
    int? BestScore,
    int? FirstScore,
    int? FinalScore,
    int? ScoreImprovement,
    string? BestRating,
    Guid? SelectedSubmissionId,
    IReadOnlyList<TaskSubmissionSummaryDto> Attempts,
    TaskSubmissionDetailDto? SelectedAttempt,
    PullRequestResultSummaryDto? PullRequest);

public enum CompletedResultLookupStatus
{
    Found,
    NotFound,
    NotCompleted
}

public sealed record CompletedResultLookup(
    CompletedResultLookupStatus Status,
    CompletedSimulationResultDto? Result = null,
    string? ScenarioCode = null,
    string? ScenarioTitle = null);

public sealed record CompletedSimulationResultViewModel(
    CompletedResultLookupStatus Status,
    CompletedSimulationResultDto? Result,
    string? ScenarioCode,
    string? ScenarioTitle,
    string PlayerName,
    string PlayerInitials);
