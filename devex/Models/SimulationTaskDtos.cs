namespace devex.Models;

public static class SimulationTaskStatus
{
    public const string Todo = "todo";
    public const string InProgress = "in_progress";
    public const string InReview = "in_review";
    public const string Done = "done";

    public static readonly IReadOnlyList<string> All = [Todo, InProgress, InReview, Done];

    public static bool TryNormalize(string? value, out string normalized)
    {
        switch (value?.Trim().ToLowerInvariant())
        {
            case "todo":
            case "to_do":
            case "to do":
                normalized = Todo;
                return true;
            case "in_progress":
            case "in-progress":
            case "in progress":
                normalized = InProgress;
                return true;
            case "in_review":
            case "in-review":
            case "in review":
                normalized = InReview;
                return true;
            case "done":
                normalized = Done;
                return true;
            default:
                normalized = string.Empty;
                return false;
        }
    }

    public static string FormatLabel(string status) => status switch
    {
        InProgress => "In Progress",
        InReview => "In Review",
        Done => "Done",
        _ => "To Do"
    };
}

public static class SimulationTaskSubStatus
{
    public const string ChangesRequested = "changes_requested";
    public const string Blocked = "blocked";

    public static bool TryNormalize(string? value, out string? normalized)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            normalized = null;
            return true;
        }

        normalized = value.Trim().ToLowerInvariant() switch
        {
            "changes_requested" or "changes-requested" or "changes requested" => ChangesRequested,
            "blocked" => Blocked,
            _ => null
        };
        return normalized is not null;
    }

    public static bool IsValid(string? value) =>
        value is null or ChangesRequested or Blocked;
}

public static class SimulationTaskOwnerKind
{
    public const string Unassigned = "unassigned";
    public const string Learner = "learner";
    public const string Teammate = "teammate";

    public static bool TryNormalize(string? value, out string normalized)
    {
        normalized = value?.Trim().ToLowerInvariant() switch
        {
            "unassigned" => Unassigned,
            "learner" => Learner,
            "teammate" => Teammate,
            _ => string.Empty
        };
        return normalized.Length > 0;
    }

    public static bool IsValid(string? value) =>
        value is Unassigned or Learner or Teammate;
}

public static class TaskChangeSource
{
    public const string Manual = "manual";
    public const string Claim = "claim";
    public const string AutoDraft = "auto_draft";
    public const string AutoSubmission = "auto_submission";
    public const string AutoPr = "auto_pr";
    public const string AutoChat = "auto_chat";
    public const string TeamScript = "team_script";

    public static bool IsValid(string? value) =>
        value is Manual or Claim or AutoDraft or AutoSubmission or AutoPr or AutoChat or TeamScript;
}

public sealed record TaskStatusHistoryItemDto(
    Guid Id,
    string? FromStatus,
    string ToStatus,
    DateTimeOffset ChangedAt,
    string? Note,
    string? SubStatus = null,
    string ChangeSource = TaskChangeSource.Manual,
    string? ActorName = null,
    string? ActorRole = null);

public sealed record TaskActivityTimelineItemDto(
    Guid Id,
    string Kind,
    DateTimeOffset OccurredAt,
    string Title,
    string? Summary,
    string? FromStatus = null,
    string? ToStatus = null,
    string? SubStatus = null,
    string? ChangeSource = null,
    string? ActorName = null,
    string? ActorRole = null,
    string? Verdict = null);

public sealed record SimulationTaskDto(
    Guid Id,
    Guid EnrollmentId,
    string RequirementId,
    string TaskKey,
    string Title,
    string Description,
    IReadOnlyList<string> AcceptanceCriteria,
    string Status,
    int SortOrder,
    DateTimeOffset DueAt,
    DateTimeOffset AssignedAt,
    DateTimeOffset StatusChangedAt,
    DateTimeOffset? CompletedAt,
    IReadOnlyList<TaskStatusHistoryItemDto> History,
    string? SubStatus = null,
    string OwnerKind = SimulationTaskOwnerKind.Learner,
    bool IsLearnerEligible = true,
    string? AssigneePersonaId = null,
    string? AssigneeName = null,
    string? AssigneeTitle = null,
    string? AssigneeInitials = null);

public sealed record TaskBoardProgressDto(
    int TotalTasks,
    int TodoCount,
    int InProgressCount,
    int InReviewCount,
    int DoneCount,
    int CompletionPercent);

public sealed record TaskBoardResponse(
    ScenarioSummaryDto Scenario,
    ScenarioEnrollmentSummaryDto Enrollment,
    TaskBoardProgressDto Progress,
    IReadOnlyList<SimulationTaskDto> Tasks,
    bool IsReadOnlyArchive = false,
    Guid? ActiveTaskId = null,
    TaskBoardProgressDto? SquadProgress = null);

public sealed record UpdateTaskStatusRequest(
    string Status,
    string? Note = null,
    string? SubStatus = null,
    bool ClearSubStatus = false);

public sealed record TaskStatusUpdateResponse(
    SimulationTaskDto Task,
    TaskBoardProgressDto Progress,
    string Message,
    bool AutoResumed = false,
    TeamUpdateNotificationDto? TeamUpdate = null);

public sealed record TaskBoardSwitcherItemDto(
    string ScenarioCode,
    string TicketId,
    string ScenarioTitle,
    string EnrollmentStatus);

public sealed record TaskBoardViewModel(
    TaskBoardResponse? Board,
    string PlayerName,
    string PlayerRole,
    IReadOnlyList<TaskBoardSwitcherItemDto>? EnrolledBoards = null);
