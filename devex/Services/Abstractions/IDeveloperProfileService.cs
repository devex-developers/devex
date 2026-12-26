using devex.Models;

namespace devex.Services;

public interface IDeveloperProfileService
{
    Task<bool> IsUsernameAvailableAsync(
        string username,
        string? excludeUserId = null,
        CancellationToken ct = default);

    Task<DeveloperProfile> CreateDeveloperProfileAsync(
        CreateDeveloperProfileInput input,
        CancellationToken ct = default);

    Task<DeveloperProfile?> GetDeveloperProfileAsync(
        string userId,
        CancellationToken ct = default);

    Task<DeveloperProfile?> UpdateDeveloperProfileAsync(
        string userId,
        UpdateDeveloperProfileInput updates,
        CancellationToken ct = default);

    Task<bool> DeleteDeveloperProfileAsync(
        string userId,
        CancellationToken ct = default);
}
