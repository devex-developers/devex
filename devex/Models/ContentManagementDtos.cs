namespace devex.Models;

public sealed record ScenarioRequirementDto(
    string? Id,
    string? Title,
    string? Description,
    IReadOnlyList<string>? AcceptanceCriteria);

public sealed record ScenarioTaskDto(
    string? Id,
    string? Title,
    string? Description,
    IReadOnlyList<string>? AcceptanceCriteria,
    int DeadlineOffsetHours,
    int SortOrder);

public sealed record ScenarioStarterFileAuthoringDto(
    string? VirtualPath,
    string? Content,
    bool IsReadOnly,
    bool IsEntryPoint,
    int SortOrder,
    string? DiskSourcePath = null);

public sealed record ScenarioEvaluationCriteriaDto(
    int CorrectnessWeight,
    int BuildWeight,
    int QualityWeight,
    int PassThreshold,
    bool RequireAllTestsPass,
    IReadOnlyList<string>? CustomChecks);

public sealed record ScenarioCustomPersonaDto(
    string? Id,
    string? Name,
    string? Title,
    string? KickoffMessage);

public sealed record ScenarioBlockedHintDto(
    IReadOnlyList<string>? Keywords,
    string? Reply,
    string? SpeakerId = null);

public sealed record ScenarioTeamScriptsDto(
    string? PmName,
    string? PmTitle,
    string? LeadName,
    string? QaName,
    string? QaTitle,
    string? KickoffPm,
    string? KickoffLead,
    string? FirstDraftSaved,
    string? AllTestsPassedLead,
    IReadOnlyList<ScenarioBlockedHintDto>? BlockedHints,
    IReadOnlyList<ScenarioCustomPersonaDto>? CustomPersonas = null);

public sealed record ScenarioRunnerSpecDto(
    string? TargetFramework,
    int TimeoutSeconds,
    int MemoryLimitMb,
    string? CpuLimit,
    bool NetworkDisabled);

public sealed record SaveScenarioCompanyInput(
    string? Name,
    string? Location,
    string? Industry,
    string? Summary);

public sealed record SaveScenarioTeamInput(
    string? SquadName,
    string? LeadRole,
    string? TicketId,
    string? SprintGoal);

public sealed record ContentScenarioSummaryDto(
    Guid Id,
    string Code,
    string Title,
    string RoleTrack,
    string DifficultyLevel,
    string SourceType,
    string ContentStatus,
    bool IsPublished,
    int XpReward,
    int EstimatedMinutes,
    IReadOnlyList<string> RequiredSkills,
    int StarterFileCount,
    int TestCaseCount,
    int TaskCount,
    int EnrollmentCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt);

public sealed record ContentScenarioDetailDto(
    Guid Id,
    string Code,
    string Title,
    string RoleTrack,
    string DifficultyLevel,
    string SourceType,
    string ContentStatus,
    bool IsPublished,
    int XpReward,
    int EstimatedMinutes,
    IReadOnlyList<string> RequiredSkills,
    ScenarioCompanyContextDto CompanyContext,
    ScenarioTeamContextDto TeamContext,
    ScenarioTeamScriptsDto TeamScripts,
    string Overview,
    IReadOnlyList<ScenarioRequirementDto> FunctionalRequirements,
    IReadOnlyList<string> Constraints,
    IReadOnlyList<ScenarioTaskDto> Tasks,
    IReadOnlyList<ScenarioStarterFileAuthoringDto> StarterFiles,
    string TestSuiteSource,
    string SampleRunnerSource,
    IReadOnlyList<TestCaseMetadataDto> ParsedTests,
    ScenarioEvaluationCriteriaDto EvaluationCriteria,
    ScenarioRunnerSpecDto RunnerSpec,
    string? TemplateId,
    int EnrollmentCount,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    DateTimeOffset? ArchivedAt);

public sealed record SaveScenarioRequest(
    string? Code,
    string? Title,
    string? RoleTrack,
    string? DifficultyLevel,
    string? SourceType,
    int XpReward,
    int EstimatedMinutes,
    IReadOnlyList<string>? RequiredSkills,
    SaveScenarioCompanyInput? CompanyContext,
    SaveScenarioTeamInput? TeamContext,
    ScenarioTeamScriptsDto? TeamScripts,
    string? Overview,
    IReadOnlyList<ScenarioRequirementDto>? FunctionalRequirements,
    IReadOnlyList<string>? Constraints,
    IReadOnlyList<ScenarioTaskDto>? Tasks,
    IReadOnlyList<ScenarioStarterFileAuthoringDto>? StarterFiles,
    string? TestSuiteSource,
    string? SampleRunnerSource,
    ScenarioEvaluationCriteriaDto? EvaluationCriteria,
    ScenarioRunnerSpecDto? RunnerSpec,
    string? TemplateId,
    bool PublishNow = false);

public sealed record ContentCatalogStatsDto(
    int TotalScenarios,
    int PublishedCount,
    int DraftCount,
    int ArchivedCount);

public sealed record ContentScenariosListResponse(
    IReadOnlyList<ContentScenarioSummaryDto> Scenarios,
    ContentCatalogStatsDto Stats);

public sealed record ScenarioTemplateDto(
    string Id,
    string Name,
    string Summary,
    string DifficultyLevel,
    string RoleTrack,
    int XpReward,
    int EstimatedMinutes,
    IReadOnlyList<string> RequiredSkills,
    ScenarioCompanyContextDto CompanyContext,
    ScenarioTeamContextDto TeamContext,
    ScenarioTeamScriptsDto TeamScripts,
    string Overview,
    IReadOnlyList<ScenarioRequirementDto> FunctionalRequirements,
    IReadOnlyList<string> Constraints,
    IReadOnlyList<ScenarioTaskDto> Tasks,
    IReadOnlyList<ScenarioStarterFileAuthoringDto> StarterFiles,
    string TestSuiteSource,
    string SampleRunnerSource,
    ScenarioEvaluationCriteriaDto EvaluationCriteria,
    ScenarioRunnerSpecDto RunnerSpec);

public sealed record RunnerEnvironmentSpecDto(
    string TargetFramework,
    string Language,
    string FrameworkReference,
    string DockerImage,
    string ConfiguredMode,
    string ActiveBackend,
    bool DockerAvailable,
    int MaxTimeoutSeconds,
    int CompileTimeoutSeconds,
    int MaxMemoryLimitMb,
    string MaxCpuLimit,
    int PidsLimit,
    int MaxFileCount,
    int MaxTotalCodeBytes,
    bool NetworkDisabled,
    string HarnessNamespace,
    string TestSuiteContract,
    string SampleRunnerContract);

public sealed record RunnerAlignmentIssueDto(
    string Severity,
    string Code,
    string Message);

public sealed record ValidateRunnerRequest(
    string? ScenarioCode,
    IReadOnlyList<ScenarioStarterFileAuthoringDto>? StarterFiles,
    string? TestSuiteSource,
    string? SampleRunnerSource,
    ScenarioRunnerSpecDto? RunnerSpec,
    bool RunSampleHarness = false);

public sealed record RunnerValidationResultDto(
    bool Aligned,
    IReadOnlyList<RunnerAlignmentIssueDto> Issues,
    IReadOnlyList<TestCaseMetadataDto> ParsedTests,
    TestRunResponse? TestRun,
    CodeRunResponse? SampleRun);

public sealed record ContentStudioViewModel(
    ContentScenariosListResponse InitialCatalog,
    IReadOnlyList<ScenarioTemplateDto> Templates,
    RunnerEnvironmentSpecDto RunnerSpec,
    string ActorName,
    string ActorRole);
