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

public sealed record TaskStatusHistoryItemDto(
    Guid Id,
    string? FromStatus,
    string ToStatus,
    DateTimeOffset ChangedAt,
    string? Note);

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
    IReadOnlyList<TaskStatusHistoryItemDto> History);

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
    IReadOnlyList<SimulationTaskDto> Tasks);

public sealed record UpdateTaskStatusRequest(
    string Status,
    string? Note = null);

public sealed record TaskStatusUpdateResponse(
    SimulationTaskDto Task,
    TaskBoardProgressDto Progress,
    string Message);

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
