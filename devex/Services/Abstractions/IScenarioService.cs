using devex.Data.Entities;
using devex.Models;

namespace devex.Services;

public interface IScenarioService
{
    Task<ScenarioCatalogResponse> ListPublishedScenariosAsync(
        string? query,
        DifficultyLevel? difficulty,
        IReadOnlyCollection<string>? skills,
        string? roleTrack,
        Guid? userId = null,
        EnrollmentStatus? enrollmentStatus = null,
        CancellationToken ct = default);

    Task<ScenarioDetailDto?> GetScenarioForPreviewAsync(
        string idOrCode,
        CancellationToken ct = default);

    Task<ScenarioDetailDto?> GetPublishedScenarioAsync(
        string idOrCode,
        Guid? userId = null,
        CancellationToken ct = default);
}
