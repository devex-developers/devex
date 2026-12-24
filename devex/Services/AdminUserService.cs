using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;

namespace devex.Services;

public sealed class AdminActionException(string message, int statusCode = StatusCodes.Status400BadRequest)
    : Exception(message)
{
    public int StatusCode { get; } = statusCode;
}

/// <summary>
/// Secure user directory, role management, and account deactivation service (Spec: FR-37, FR-38).
/// Enforces server-side invariants: admins cannot deactivate or demote themselves,
/// nor remove the last active administrator account.
/// </summary>
public sealed class AdminUserService
{
    private readonly AppDbContext _db;
    private readonly ILogger<AdminUserService> _logger;
    private readonly AuthSessionCache? _sessionCache;

    public AdminUserService(
        AppDbContext db,
        ILogger<AdminUserService> logger,
        AuthSessionCache? sessionCache = null)
    {
        _db = db;
        _logger = logger;
        _sessionCache = sessionCache;
    }

    public async Task<AdminUsersListResponse> ListUsersAsync(
        string? query,
        string? roleFilter,
        string? statusFilter,
        int page = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        page = Math.Max(1, page);
        pageSize = Math.Clamp(pageSize, 5, 100);

        var profiles = await _db.DeveloperProfiles
            .AsNoTracking()
            .Include(p => p.AuthUser)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync(ct);

        var enrollmentAgg = await _db.SimulationEnrollments
            .AsNoTracking()
            .GroupBy(e => e.UserId)
            .Select(g => new
            {
                UserId = g.Key,
                Active = g.Count(e => e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Paused),
                Completed = g.Count(e => e.Status == EnrollmentStatus.Completed)
            })
            .ToDictionaryAsync(x => x.UserId, ct);

        var submissionAgg = await _db.TaskSubmissions
            .AsNoTracking()
            .GroupBy(s => s.UserId)
            .Select(g => new { UserId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.UserId, x => x.Count, ct);

        var stats = new AdminDirectoryStatsDto(
            TotalUsers: profiles.Count,
            LearnerCount: profiles.Count(p => p.Role == UserRole.Learner),
            ContentCreatorCount: profiles.Count(p => p.Role == UserRole.ContentCreator),
            AdminCount: profiles.Count(p => p.Role == UserRole.Admin),
            ActiveCount: profiles.Count(p => p.IsActive),
            DeactivatedCount: profiles.Count(p => !p.IsActive));

        IEnumerable<DeveloperProfileEntity> filtered = profiles;

        if (!string.IsNullOrWhiteSpace(roleFilter))
        {
            var normalizedRole = roleFilter.Trim().ToLowerInvariant();
            if (UserRoles.IsValid(normalizedRole))
            {
                var parsedRole = PostgresEnumMappings.ParseUserRole(normalizedRole);
                filtered = filtered.Where(p => p.Role == parsedRole);
            }
        }

        if (!string.IsNullOrWhiteSpace(statusFilter))
        {
            var normalizedStatus = statusFilter.Trim().ToLowerInvariant();
            if (normalizedStatus == "active")
            {
                filtered = filtered.Where(p => p.IsActive);
            }
            else if (normalizedStatus == "deactivated")
            {
                filtered = filtered.Where(p => !p.IsActive);
            }
        }

        if (!string.IsNullOrWhiteSpace(query))
        {
            var term = query.Trim();
            filtered = filtered.Where(p =>
                ContainsIgnoreCase(p.DisplayName, term)
                || ContainsIgnoreCase(p.Username, term)
                || ContainsIgnoreCase(p.AuthUser?.Email, term)
                || ContainsIgnoreCase(p.SchoolOrOrganization, term)
                || p.UserId.ToString().Contains(term, StringComparison.OrdinalIgnoreCase));
        }

        var matched = filtered.ToList();
        var totalMatching = matched.Count;
        var totalPages = Math.Max(1, (int)Math.Ceiling((double)totalMatching / pageSize));
        page = Math.Clamp(page, 1, totalPages);

        var paged = matched
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .Select(p =>
            {
                enrollmentAgg.TryGetValue(p.UserId, out var eStats);
                submissionAgg.TryGetValue(p.UserId, out var subCount);
                return new AdminUserSummaryDto(
                    UserId: p.UserId,
                    DisplayName: p.DisplayName,
                    Email: p.AuthUser?.Email,
                    Username: p.Username,
                    Role: p.Role.ToDbString(),
                    ExperienceLevel: p.ExperienceLevel.ToDbString(),
                    SchoolOrOrganization: p.SchoolOrOrganization,
                    IsActive: p.IsActive,
                    DeactivatedAt: p.DeactivatedAt,
                    CreatedAt: p.CreatedAt,
                    UpdatedAt: p.UpdatedAt,
                    ActiveEnrollments: eStats?.Active ?? 0,
                    CompletedEnrollments: eStats?.Completed ?? 0,
                    TotalSubmissions: subCount);
            })
            .ToList();

        return new AdminUsersListResponse(paged, stats, totalMatching, page, pageSize);
    }

    public async Task<AdminUserDetailDto?> GetUserDetailAsync(
        Guid targetUserId,
        Guid actorUserId,
        CancellationToken ct = default)
    {
        var profile = await _db.DeveloperProfiles
            .AsNoTracking()
            .Include(p => p.AuthUser)
            .FirstOrDefaultAsync(p => p.UserId == targetUserId, ct);

        if (profile is null)
        {
            return null;
        }

        var enrollments = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .Where(e => e.UserId == targetUserId)
            .ToListAsync(ct);

        var totalSubmissions = await _db.TaskSubmissions
            .AsNoTracking()
            .CountAsync(s => s.UserId == targetUserId, ct);

        var activeCount = enrollments.Count(e => e.Status == EnrollmentStatus.Active);
        var pausedCount = enrollments.Count(e => e.Status == EnrollmentStatus.Paused);
        var completedCount = enrollments.Count(e => e.Status == EnrollmentStatus.Completed);
        var earnedXp = enrollments
            .Where(e => e.Status == EnrollmentStatus.Completed && e.Scenario is not null)
            .Sum(e => e.Scenario!.XpReward);

        return new AdminUserDetailDto(
            UserId: profile.UserId,
            DisplayName: profile.DisplayName,
            Email: profile.AuthUser?.Email,
            Username: profile.Username,
            Bio: profile.Bio,
            Role: profile.Role.ToDbString(),
            ExperienceLevel: profile.ExperienceLevel.ToDbString(),
            SchoolOrOrganization: profile.SchoolOrOrganization,
            GithubUrl: profile.GithubUrl,
            PortfolioUrl: profile.PortfolioUrl,
            Skills: [.. profile.Skills],
            IsActive: profile.IsActive,
            DeactivatedAt: profile.DeactivatedAt,
            CreatedAt: profile.CreatedAt,
            UpdatedAt: profile.UpdatedAt,
            ActiveEnrollments: activeCount,
            PausedEnrollments: pausedCount,
            CompletedEnrollments: completedCount,
            TotalSubmissions: totalSubmissions,
            EarnedXp: earnedXp,
            IsSelf: targetUserId == actorUserId);
    }

    public async Task<AdminUserDetailDto> SetUserActiveStatusAsync(
        Guid actorUserId,
        Guid targetUserId,
        bool isActive,
        string? reason,
        string? clientIp,
        CancellationToken ct = default)
    {
        if (targetUserId == actorUserId && !isActive)
        {
            throw new AdminActionException("You cannot deactivate your own administrator account.");
        }

        var profile = await _db.DeveloperProfiles
            .FirstOrDefaultAsync(p => p.UserId == targetUserId, ct);

        if (profile is null)
        {
            throw new AdminActionException("User account not found.", StatusCodes.Status404NotFound);
        }

        if (!isActive && profile.Role == UserRole.Admin && profile.IsActive)
        {
            var otherActiveAdmins = await _db.DeveloperProfiles
                .AsNoTracking()
                .CountAsync(p => p.Role == UserRole.Admin && p.IsActive && p.UserId != targetUserId, ct);

            if (otherActiveAdmins == 0)
            {
                throw new AdminActionException("Cannot deactivate the last active administrator account.");
            }
        }

        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmedReason is { Length: > 300 })
        {
            throw new AdminActionException("Reason must be 300 characters or fewer.");
        }

        var now = DateTimeOffset.UtcNow;
        var previousStatus = profile.IsActive;
        profile.IsActive = isActive;
        profile.DeactivatedAt = isActive ? null : now;
        profile.UpdatedAt = now;

        await _db.SaveChangesAsync(ct);
        _sessionCache?.InvalidateUser(targetUserId.ToString());

        _logger.LogInformation(
            "ADMIN_AUDIT action={Action} actorUserId={ActorUserId} targetUserId={TargetUserId} previousActive={PreviousActive} nextActive={NextActive} reason={Reason} clientIp={ClientIp}",
            isActive ? "USER_REACTIVATE" : "USER_DEACTIVATE",
            actorUserId,
            targetUserId,
            previousStatus,
            isActive,
            trimmedReason ?? "-",
            clientIp ?? "unknown");

        return (await GetUserDetailAsync(targetUserId, actorUserId, ct))!;
    }

    public async Task<AdminUserDetailDto> UpdateUserRoleAsync(
        Guid actorUserId,
        Guid targetUserId,
        string role,
        string? clientIp,
        CancellationToken ct = default)
    {
        var normalized = (role ?? string.Empty).Trim().ToLowerInvariant();
        if (!UserRoles.IsValid(normalized))
        {
            throw new AdminActionException("Invalid role. Must be learner, content_creator, or admin.");
        }

        var nextRole = PostgresEnumMappings.ParseUserRole(normalized);

        if (targetUserId == actorUserId && nextRole != UserRole.Admin)
        {
            throw new AdminActionException("You cannot demote your own administrator account.");
        }

        var profile = await _db.DeveloperProfiles
            .FirstOrDefaultAsync(p => p.UserId == targetUserId, ct);

        if (profile is null)
        {
            throw new AdminActionException("User account not found.", StatusCodes.Status404NotFound);
        }

        if (profile.Role == UserRole.Admin && nextRole != UserRole.Admin)
        {
            var otherActiveAdmins = await _db.DeveloperProfiles
                .AsNoTracking()
                .CountAsync(p => p.Role == UserRole.Admin && p.IsActive && p.UserId != targetUserId, ct);

            if (otherActiveAdmins == 0)
            {
                throw new AdminActionException("Cannot change the role of the last active administrator account.");
            }
        }

        var previousRole = profile.Role.ToDbString();
        profile.Role = nextRole;
        profile.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        _sessionCache?.InvalidateUser(targetUserId.ToString());

        _logger.LogInformation(
            "ADMIN_AUDIT action=USER_ROLE_CHANGE actorUserId={ActorUserId} targetUserId={TargetUserId} previousRole={PreviousRole} nextRole={NextRole} clientIp={ClientIp}",
            actorUserId,
            targetUserId,
            previousRole,
            normalized,
            clientIp ?? "unknown");

        return (await GetUserDetailAsync(targetUserId, actorUserId, ct))!;
    }

    public async Task<AdminUserDetailDto> UpdateUserAccountAsync(
        Guid actorUserId,
        Guid targetUserId,
        UpdateUserAccountRequest request,
        string? clientIp,
        CancellationToken ct = default)
    {
        var displayName = (request.DisplayName ?? string.Empty).Trim();
        if (displayName.Length < 2 || displayName.Length > 80)
        {
            throw new AdminActionException("Display name must be between 2 and 80 characters.");
        }

        var school = string.IsNullOrWhiteSpace(request.SchoolOrOrganization)
            ? null
            : request.SchoolOrOrganization.Trim();
        if (school is { Length: > 120 })
        {
            throw new AdminActionException("School or organization must be 120 characters or fewer.");
        }

        var profile = await _db.DeveloperProfiles
            .FirstOrDefaultAsync(p => p.UserId == targetUserId, ct);

        if (profile is null)
        {
            throw new AdminActionException("User account not found.", StatusCodes.Status404NotFound);
        }

        profile.DisplayName = displayName;
        profile.SchoolOrOrganization = school;

        if (!string.IsNullOrWhiteSpace(request.ExperienceLevel))
        {
            var normalizedLevel = request.ExperienceLevel.Trim().ToLowerInvariant();
            if (!ExperienceLevels.IsValid(normalizedLevel))
            {
                throw new AdminActionException("Invalid experience level.");
            }
            profile.ExperienceLevel = PostgresEnumMappings.ParseExperienceLevel(normalizedLevel);
        }

        profile.UpdatedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync(ct);
        _sessionCache?.InvalidateUser(targetUserId.ToString());

        _logger.LogInformation(
            "ADMIN_AUDIT action=USER_ACCOUNT_UPDATE actorUserId={ActorUserId} targetUserId={TargetUserId} clientIp={ClientIp}",
            actorUserId,
            targetUserId,
            clientIp ?? "unknown");

        return (await GetUserDetailAsync(targetUserId, actorUserId, ct))!;
    }

    public async Task<bool> IsLastActiveAdminAsync(Guid userId, CancellationToken ct = default)
    {
        var isAdmin = await _db.DeveloperProfiles
            .AsNoTracking()
            .AnyAsync(p => p.UserId == userId && p.Role == UserRole.Admin && p.IsActive, ct);

        if (!isAdmin)
        {
            return false;
        }

        var otherActiveAdmins = await _db.DeveloperProfiles
            .AsNoTracking()
            .CountAsync(p => p.Role == UserRole.Admin && p.IsActive && p.UserId != userId, ct);

        return otherActiveAdmins == 0;
    }

    private static bool ContainsIgnoreCase(string? source, string term) =>
        !string.IsNullOrEmpty(source) && source.Contains(term, StringComparison.OrdinalIgnoreCase);
}
