namespace devex.Models;

public sealed record AdminUserSummaryDto(
    Guid UserId,
    string DisplayName,
    string? Email,
    string? Username,
    string Role,
    string ExperienceLevel,
    string? SchoolOrOrganization,
    bool IsActive,
    DateTimeOffset? DeactivatedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int ActiveEnrollments,
    int CompletedEnrollments,
    int TotalSubmissions);

public sealed record AdminUserDetailDto(
    Guid UserId,
    string DisplayName,
    string? Email,
    string? Username,
    string? Bio,
    string Role,
    string ExperienceLevel,
    string? SchoolOrOrganization,
    string? GithubUrl,
    string? PortfolioUrl,
    IReadOnlyList<string> Skills,
    bool IsActive,
    DateTimeOffset? DeactivatedAt,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int ActiveEnrollments,
    int PausedEnrollments,
    int CompletedEnrollments,
    int TotalSubmissions,
    int EarnedXp,
    bool IsSelf);

public sealed record AdminDirectoryStatsDto(
    int TotalUsers,
    int LearnerCount,
    int ContentCreatorCount,
    int AdminCount,
    int ActiveCount,
    int DeactivatedCount);

public sealed record AdminUsersListResponse(
    IReadOnlyList<AdminUserSummaryDto> Users,
    AdminDirectoryStatsDto Stats,
    int TotalMatching,
    int Page,
    int PageSize);

public sealed record UpdateUserStatusRequest(
    bool IsActive,
    string? Reason);

public sealed record UpdateUserRoleRequest(
    string? Role);

public sealed record UpdateUserAccountRequest(
    string? DisplayName,
    string? SchoolOrOrganization,
    string? ExperienceLevel);

public sealed record AdminUsersViewModel(
    AdminUsersListResponse InitialDirectory,
    string AdminName,
    string AdminUserId);
