using devex.Models;
using Npgsql;
using NpgsqlTypes;

namespace devex.Services;

public sealed class DeveloperProfileService
{
    private readonly NeonDatabase _db;

    public DeveloperProfileService(NeonDatabase db)
    {
        _db = db;
    }

    public async Task<bool> IsUsernameAvailableAsync(
        string username,
        string? excludeUserId = null,
        CancellationToken ct = default)
    {
        await using var conn = await _db.GetDataSource().OpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();

        if (!string.IsNullOrWhiteSpace(excludeUserId))
        {
            cmd.CommandText = """
                SELECT 1
                FROM public.developer_profiles
                WHERE LOWER(username) = LOWER(@username)
                  AND user_id <> @excludeUserId::uuid
                LIMIT 1
                """;
            cmd.Parameters.AddWithValue("username", username);
            cmd.Parameters.AddWithValue("excludeUserId", excludeUserId);
        }
        else
        {
            cmd.CommandText = """
                SELECT 1
                FROM public.developer_profiles
                WHERE LOWER(username) = LOWER(@username)
                LIMIT 1
                """;
            cmd.Parameters.AddWithValue("username", username);
        }

        var result = await cmd.ExecuteScalarAsync(ct);
        return result is null;
    }

    /// <summary>
    /// Creates a developer profile for a newly registered user.
    /// Public registrations are always assigned the `learner` role (FR-38).
    /// </summary>
    public async Task<DeveloperProfile> CreateDeveloperProfileAsync(
        CreateDeveloperProfileInput input,
        CancellationToken ct = default)
    {
        var skills = input.Skills is { Count: > 0 }
            ? input.Skills.ToArray()
            : ["C#", ".NET"];

        await using var conn = await _db.GetDataSource().OpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            INSERT INTO public.developer_profiles (
              user_id,
              role,
              display_name,
              username,
              bio,
              experience_level,
              school_or_organization,
              github_url,
              portfolio_url,
              skills
            )
            VALUES (
              @userId::uuid,
              'learner'::public.user_role,
              @displayName,
              @username,
              @bio,
              @experienceLevel::public.experience_level,
              @schoolOrOrg,
              @githubUrl,
              @portfolioUrl,
              @skills
            )
            ON CONFLICT (user_id) DO UPDATE SET
              display_name = EXCLUDED.display_name,
              updated_at = NOW()
            RETURNING
              user_id::text,
              role::text,
              display_name,
              username,
              bio,
              experience_level::text,
              school_or_organization,
              github_url,
              portfolio_url,
              skills,
              is_active,
              deactivated_at,
              created_at,
              updated_at
            """;

        cmd.Parameters.AddWithValue("userId", input.UserId);
        cmd.Parameters.AddWithValue("displayName", input.DisplayName);
        cmd.Parameters.AddWithValue("username", (object?)input.Username ?? DBNull.Value);
        cmd.Parameters.AddWithValue("bio", (object?)input.Bio ?? DBNull.Value);
        cmd.Parameters.AddWithValue("experienceLevel", input.ExperienceLevel ?? ExperienceLevels.Student);
        cmd.Parameters.AddWithValue("schoolOrOrg", (object?)input.SchoolOrOrganization ?? DBNull.Value);
        cmd.Parameters.AddWithValue("githubUrl", (object?)input.GithubUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("portfolioUrl", (object?)input.PortfolioUrl ?? DBNull.Value);
        cmd.Parameters.Add(new NpgsqlParameter("skills", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = skills });

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        if (!await reader.ReadAsync(ct))
        {
            throw new InvalidOperationException("Failed to create developer profile.");
        }

        return MapProfileRow(reader);
    }

    public async Task<DeveloperProfile?> GetDeveloperProfileAsync(
        string userId,
        CancellationToken ct = default)
    {
        await using var conn = await _db.GetDataSource().OpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            SELECT
              user_id::text,
              role::text,
              display_name,
              username,
              bio,
              experience_level::text,
              school_or_organization,
              github_url,
              portfolio_url,
              skills,
              is_active,
              deactivated_at,
              created_at,
              updated_at
            FROM public.developer_profiles
            WHERE user_id = @userId::uuid
            LIMIT 1
            """;
        cmd.Parameters.AddWithValue("userId", userId);

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? MapProfileRow(reader) : null;
    }

    public async Task<DeveloperProfile?> UpdateDeveloperProfileAsync(
        string userId,
        UpdateDeveloperProfileInput updates,
        CancellationToken ct = default)
    {
        var existing = await GetDeveloperProfileAsync(userId, ct);
        if (existing is null)
            return null;

        var nextDisplayName = updates.HasDisplayName ? updates.DisplayName! : existing.DisplayName;
        var nextUsername = updates.HasUsername ? updates.Username : existing.Username;
        var nextBio = updates.HasBio ? updates.Bio : existing.Bio;
        var nextExperienceLevel = updates.HasExperienceLevel ? updates.ExperienceLevel! : existing.ExperienceLevel;
        var nextSchoolOrOrg = updates.HasSchoolOrOrganization ? updates.SchoolOrOrganization : existing.SchoolOrOrganization;
        var nextGithubUrl = updates.HasGithubUrl ? updates.GithubUrl : existing.GithubUrl;
        var nextPortfolioUrl = updates.HasPortfolioUrl ? updates.PortfolioUrl : existing.PortfolioUrl;
        var nextSkills = updates.HasSkills && updates.Skills is not null
            ? updates.Skills.ToArray()
            : existing.Skills.ToArray();

        await using var conn = await _db.GetDataSource().OpenConnectionAsync(ct);
        await using var cmd = conn.CreateCommand();
        cmd.CommandText = """
            UPDATE public.developer_profiles
            SET
              display_name = @displayName,
              username = @username,
              bio = @bio,
              experience_level = @experienceLevel::public.experience_level,
              school_or_organization = @schoolOrOrg,
              github_url = @githubUrl,
              portfolio_url = @portfolioUrl,
              skills = @skills,
              updated_at = NOW()
            WHERE user_id = @userId::uuid
            RETURNING
              user_id::text,
              role::text,
              display_name,
              username,
              bio,
              experience_level::text,
              school_or_organization,
              github_url,
              portfolio_url,
              skills,
              is_active,
              deactivated_at,
              created_at,
              updated_at
            """;

        cmd.Parameters.AddWithValue("userId", userId);
        cmd.Parameters.AddWithValue("displayName", nextDisplayName);
        cmd.Parameters.AddWithValue("username", (object?)nextUsername ?? DBNull.Value);
        cmd.Parameters.AddWithValue("bio", (object?)nextBio ?? DBNull.Value);
        cmd.Parameters.AddWithValue("experienceLevel", nextExperienceLevel);
        cmd.Parameters.AddWithValue("schoolOrOrg", (object?)nextSchoolOrOrg ?? DBNull.Value);
        cmd.Parameters.AddWithValue("githubUrl", (object?)nextGithubUrl ?? DBNull.Value);
        cmd.Parameters.AddWithValue("portfolioUrl", (object?)nextPortfolioUrl ?? DBNull.Value);
        cmd.Parameters.Add(new NpgsqlParameter("skills", NpgsqlDbType.Array | NpgsqlDbType.Text) { Value = nextSkills });

        await using var reader = await cmd.ExecuteReaderAsync(ct);
        return await reader.ReadAsync(ct) ? MapProfileRow(reader) : null;
    }

    private static DeveloperProfile MapProfileRow(NpgsqlDataReader reader)
    {
        var skills = reader.IsDBNull(9)
            ? new List<string>()
            : new List<string>(reader.GetFieldValue<string[]>(9));

        string? deactivatedAt = reader.IsDBNull(11)
            ? null
            : reader.GetFieldValue<DateTimeOffset>(11).ToUniversalTime().ToString("O");

        var createdAt = reader.GetFieldValue<DateTimeOffset>(12).ToUniversalTime().ToString("O");
        var updatedAt = reader.GetFieldValue<DateTimeOffset>(13).ToUniversalTime().ToString("O");

        return new DeveloperProfile
        {
            UserId = reader.GetString(0),
            Role = reader.GetString(1),
            DisplayName = reader.GetString(2),
            Username = reader.IsDBNull(3) ? null : reader.GetString(3),
            Bio = reader.IsDBNull(4) ? null : reader.GetString(4),
            ExperienceLevel = reader.GetString(5),
            SchoolOrOrganization = reader.IsDBNull(6) ? null : reader.GetString(6),
            GithubUrl = reader.IsDBNull(7) ? null : reader.GetString(7),
            PortfolioUrl = reader.IsDBNull(8) ? null : reader.GetString(8),
            Skills = skills,
            IsActive = reader.GetBoolean(10),
            DeactivatedAt = deactivatedAt,
            CreatedAt = createdAt,
            UpdatedAt = updatedAt
        };
    }
}
