using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;

namespace devex.Services;

public sealed class DeveloperProfileService : IDeveloperProfileService
{
    private readonly AppDbContext _db;
    private readonly AuthSessionCache? _sessionCache;

    public DeveloperProfileService(AppDbContext db, AuthSessionCache? sessionCache = null)
    {
        _db = db;
        _sessionCache = sessionCache;
    }

    public async Task<bool> IsUsernameAvailableAsync(
        string username,
        string? excludeUserId = null,
        CancellationToken ct = default)
    {
        var normalized = username.ToLowerInvariant();
        var query = _db.DeveloperProfiles
            .AsNoTracking()
            .Where(p => p.Username != null && p.Username.ToLower() == normalized);

        if (!string.IsNullOrWhiteSpace(excludeUserId) && Guid.TryParse(excludeUserId, out var excludedGuid))
        {
            query = query.Where(p => p.UserId != excludedGuid);
        }

        return !await query.AnyAsync(ct);
    }

    /// <summary>
    /// Creates a developer profile for a newly registered user.
    /// Public registrations are always assigned the `learner` role (FR-38).
    /// </summary>
    public async Task<DeveloperProfile> CreateDeveloperProfileAsync(
        CreateDeveloperProfileInput input,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(input.UserId, out var userId))
        {
            throw new ArgumentException("Invalid user ID format.", nameof(input));
        }

        var now = DateTimeOffset.UtcNow;
        var existing = await _db.DeveloperProfiles.FirstOrDefaultAsync(p => p.UserId == userId, ct);

        if (existing is not null)
        {
            existing.DisplayName = input.DisplayName;
            existing.UpdatedAt = now;
            await _db.SaveChangesAsync(ct);
            return MapToDto(existing);
        }

        var skills = input.Skills is { Count: > 0 }
            ? new List<string>(input.Skills)
            : ["C#", ".NET"];

        var entity = new DeveloperProfileEntity
        {
            UserId = userId,
            Role = UserRole.Learner,
            DisplayName = input.DisplayName,
            Username = input.Username,
            Bio = input.Bio,
            ExperienceLevel = PostgresEnumMappings.ParseExperienceLevel(input.ExperienceLevel),
            SchoolOrOrganization = input.SchoolOrOrganization,
            GithubUrl = input.GithubUrl,
            PortfolioUrl = input.PortfolioUrl,
            Skills = skills,
            IsActive = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.DeveloperProfiles.Add(entity);
        await _db.SaveChangesAsync(ct);
        return MapToDto(entity);
    }

    public async Task<DeveloperProfile?> GetDeveloperProfileAsync(
        string userId,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(userId, out var guid))
            return null;

        var entity = await _db.DeveloperProfiles
            .AsNoTracking()
            .FirstOrDefaultAsync(p => p.UserId == guid, ct);

        return entity is null ? null : MapToDto(entity);
    }

    public async Task<DeveloperProfile?> UpdateDeveloperProfileAsync(
        string userId,
        UpdateDeveloperProfileInput updates,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(userId, out var guid))
            return null;

        var entity = await _db.DeveloperProfiles
            .FirstOrDefaultAsync(p => p.UserId == guid, ct);

        if (entity is null)
            return null;

        if (updates.HasDisplayName && updates.DisplayName is not null)
            entity.DisplayName = updates.DisplayName;

        if (updates.HasUsername)
            entity.Username = updates.Username;

        if (updates.HasBio)
            entity.Bio = updates.Bio;

        if (updates.HasExperienceLevel && updates.ExperienceLevel is not null)
            entity.ExperienceLevel = PostgresEnumMappings.ParseExperienceLevel(updates.ExperienceLevel);

        if (updates.HasSchoolOrOrganization)
            entity.SchoolOrOrganization = updates.SchoolOrOrganization;

        if (updates.HasGithubUrl)
            entity.GithubUrl = updates.GithubUrl;

        if (updates.HasPortfolioUrl)
            entity.PortfolioUrl = updates.PortfolioUrl;

        if (updates.HasSkills && updates.Skills is not null)
            entity.Skills = [.. updates.Skills];

        entity.UpdatedAt = DateTimeOffset.UtcNow;

        await _db.SaveChangesAsync(ct);
        _sessionCache?.InvalidateUser(userId);
        return MapToDto(entity);
    }

    /// <summary>
    /// Purges the user's developer profile and Neon Auth user record from PostgreSQL (FR-04).
    /// Deleting from neon_auth."user" cascades to sessions, accounts, and developer_profiles.
    /// </summary>
    public async Task<bool> DeleteDeveloperProfileAsync(
        string userId,
        CancellationToken ct = default)
    {
        if (!Guid.TryParse(userId, out var guid))
            return false;

        var deletedProfiles = await _db.DeveloperProfiles
            .Where(p => p.UserId == guid)
            .ExecuteDeleteAsync(ct);

        var deletedAuthUsers = await _db.Set<NeonAuthUser>()
            .Where(u => u.Id == guid)
            .ExecuteDeleteAsync(ct);

        _sessionCache?.InvalidateUser(userId);
        return deletedProfiles > 0 || deletedAuthUsers > 0;
    }

    private static DeveloperProfile MapToDto(DeveloperProfileEntity entity) => new()
    {
        UserId = entity.UserId.ToString(),
        Role = entity.Role.ToDbString(),
        DisplayName = entity.DisplayName,
        Username = entity.Username,
        Bio = entity.Bio,
        ExperienceLevel = entity.ExperienceLevel.ToDbString(),
        SchoolOrOrganization = entity.SchoolOrOrganization,
        GithubUrl = entity.GithubUrl,
        PortfolioUrl = entity.PortfolioUrl,
        Skills = [.. entity.Skills],
        IsActive = entity.IsActive,
        DeactivatedAt = entity.DeactivatedAt?.ToUniversalTime().ToString("O"),
        CreatedAt = entity.CreatedAt.ToUniversalTime().ToString("O"),
        UpdatedAt = entity.UpdatedAt.ToUniversalTime().ToString("O")
    };
}
