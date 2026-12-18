namespace devex.Models;

public sealed record ScenarioEnrollmentSummaryDto(
    Guid Id,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? PausedAt,
    DateTimeOffset? ResumedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? DroppedAt,
    int ElapsedSeconds,
    int PauseCount,
    DateTimeOffset UpdatedAt);

public sealed record EnrollmentDetailDto(
    Guid Id,
    Guid UserId,
    Guid ScenarioId,
    string ScenarioCode,
    string ScenarioTitle,
    string RoleTrack,
    string DifficultyLevel,
    int XpReward,
    int EstimatedMinutes,
    string Status,
    DateTimeOffset StartedAt,
    DateTimeOffset? PausedAt,
    DateTimeOffset? ResumedAt,
    DateTimeOffset? CompletedAt,
    DateTimeOffset? DroppedAt,
    int ElapsedSeconds,
    int PauseCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed record EnrollmentListResponse(
    IReadOnlyList<EnrollmentDetailDto> Enrollments,
    int ActiveCount,
    int PausedCount,
    int CompletedCount,
    int DroppedCount,
    int TotalCount);

public sealed record EnrollmentActionResult(
    bool Ok,
    int StatusCode,
    string? Error = null,
    string? Message = null,
    EnrollmentDetailDto? Enrollment = null);
