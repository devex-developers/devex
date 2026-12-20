using System.Text.Json;

namespace devex.Models;

public sealed record TeamUpdateNotificationDto(
    int Count,
    string LatestAuthorName,
    string LatestAuthorTitle,
    string LatestPersonaRole,
    string Preview,
    string ScenarioCode,
    string DashboardUrl);

public sealed record TeamPersonaDto(
    string Role,
    string Name,
    string Title,
    string AvatarInitials);

public sealed record TeamFeedChannelDto(
    Guid EnrollmentId,
    Guid ScenarioId,
    string ScenarioCode,
    string ScenarioTitle,
    string TicketId,
    string SquadName,
    string CompanyName,
    string LeadRole,
    string SprintGoal,
    string DifficultyLevel,
    string EnrollmentStatus,
    int XpReward,
    int ElapsedSeconds,
    int UnreadCount,
    int TotalMessagesCount,
    DateTimeOffset LastActivityAt,
    IReadOnlyList<TeamPersonaDto> Roster);

public sealed record TeamFeedMessageDto(
    Guid Id,
    string MessageKind,
    string PersonaRole,
    string AuthorName,
    string AuthorTitle,
    string? TriggerType,
    string? TriggerLabel,
    string? StatusBadge,
    string Body,
    string? Blockers,
    JsonElement Metadata,
    bool IsRead,
    DateTimeOffset CreatedAt);

public sealed record TeamFeedOverviewDto(
    int ActiveCount,
    int PausedCount,
    int CompletedCount,
    int EarnedXp,
    int TotalUnreadCount,
    int TotalStatusReportsCount);

public sealed record TeamFeedHubResponse(
    TeamFeedOverviewDto Overview,
    IReadOnlyList<TeamFeedChannelDto> Channels,
    string? SelectedScenarioCode,
    IReadOnlyList<TeamFeedMessageDto> Messages);

public sealed record TeamFeedChannelDetailResponse(
    TeamFeedChannelDto Channel,
    IReadOnlyList<TeamFeedMessageDto> Messages,
    TeamFeedOverviewDto Overview);

public sealed record CreateStatusReportRequest(
    string? StatusBadge,
    string? Summary,
    string? Blockers);

public sealed record PostStatusReportResponse(
    string Message,
    TeamFeedMessageDto StatusReport,
    TeamFeedMessageDto? TeamReply,
    TeamFeedChannelDto Channel,
    TeamFeedOverviewDto Overview);

public sealed record MarkChannelReadResponse(
    int MarkedCount,
    int ChannelUnreadCount,
    int TotalUnreadCount);

public sealed record TeamFeedActionResult<T>(
    bool Ok,
    int StatusCode,
    string? Error = null,
    Dictionary<string, string[]>? FieldErrors = null,
    T? Data = default);

public sealed record DashboardViewModel(
    LearnerProgressDashboardDto Progress,
    TeamFeedHubResponse Hub,
    string ActiveTab,
    string PlayerName,
    string PlayerRole,
    string PlayerInitials,
    bool CanPostReports,
    bool CanManageEnrollments);
