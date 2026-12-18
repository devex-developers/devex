using System.Text.Json;

namespace devex.Models;

public sealed record ScenarioCompanyContextDto(
    string Name,
    string Location,
    string Industry,
    string Summary);

public sealed record ScenarioTeamContextDto(
    string SquadName,
    string LeadRole,
    string TicketId,
    string SprintGoal);

public sealed record ScenarioSummaryDto(
    Guid Id,
    string Code,
    string Title,
    string RoleTrack,
    string DifficultyLevel,
    string SourceType,
    int XpReward,
    int EstimatedMinutes,
    IReadOnlyList<string> RequiredSkills,
    ScenarioCompanyContextDto CompanyContext,
    ScenarioTeamContextDto TeamContext,
    string Overview,
    ScenarioEnrollmentSummaryDto? Enrollment = null);

public sealed record ScenarioDetailDto(
    Guid Id,
    string Code,
    string Title,
    string RoleTrack,
    string DifficultyLevel,
    string SourceType,
    int XpReward,
    int EstimatedMinutes,
    IReadOnlyList<string> RequiredSkills,
    ScenarioCompanyContextDto CompanyContext,
    ScenarioTeamContextDto TeamContext,
    JsonElement ProjectBrief,
    JsonElement StarterFiles,
    ScenarioEnrollmentSummaryDto? Enrollment = null);

public sealed record ScenarioCatalogResponse(
    IReadOnlyList<ScenarioSummaryDto> Scenarios,
    int TotalCount,
    IReadOnlyList<string> AvailableSkills,
    IReadOnlyList<string> AvailableRoleTracks,
    int ActiveEnrollmentCount = 0,
    int PausedEnrollmentCount = 0,
    int CompletedEnrollmentCount = 0,
    int EarnedXp = 0);

public sealed record SimulationsCatalogViewModel(
    ScenarioCatalogResponse Catalog,
    string Query,
    string Difficulty,
    IReadOnlyList<string> SelectedSkills,
    string EnrollmentStatusFilter,
    string PlayerName,
    string PlayerRole,
    bool CanEnroll);
