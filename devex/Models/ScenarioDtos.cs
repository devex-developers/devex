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
    string Overview);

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
    JsonElement StarterFiles);

public sealed record ScenarioCatalogResponse(
    IReadOnlyList<ScenarioSummaryDto> Scenarios,
    int TotalCount,
    IReadOnlyList<string> AvailableSkills,
    IReadOnlyList<string> AvailableRoleTracks);

public sealed record SimulationsCatalogViewModel(
    ScenarioCatalogResponse Catalog,
    string Query,
    string Difficulty,
    IReadOnlyList<string> SelectedSkills,
    string PlayerName,
    string PlayerRole);
