using devex.Data.Entities;
using devex.Models;

namespace devex.Services;

public interface IEnrollmentService
{
    Task<EnrollmentListResponse> ListForUserAsync(
        Guid userId,
        EnrollmentStatus? statusFilter = null,
        CancellationToken ct = default);

    Task<Dictionary<Guid, ScenarioEnrollmentSummaryDto>> GetUserEnrollmentMapAsync(
        Guid userId,
        CancellationToken ct = default);

    Task<EnrollmentDetailDto?> GetForUserAsync(
        Guid userId,
        string idOrCode,
        CancellationToken ct = default);

    Task<EnrollmentActionResult> EnrollAndStartAsync(
        Guid userId,
        string scenarioIdOrCode,
        CancellationToken ct = default);

    Task<EnrollmentActionResult> PauseAsync(
        Guid userId,
        string idOrCode,
        CancellationToken ct = default);

    Task<EnrollmentActionResult> ResumeAsync(
        Guid userId,
        string idOrCode,
        CancellationToken ct = default);

    Task<EnrollmentActionResult> DropAsync(
        Guid userId,
        string idOrCode,
        CancellationToken ct = default);
}
