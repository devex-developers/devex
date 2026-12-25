namespace devex.Models;

public sealed record WorkspaceDraftFileInput(
    string Path,
    string? Content,
    string? Language = null);

public sealed record SaveWorkspaceDraftRequest(
    IReadOnlyList<WorkspaceDraftFileInput>? Files,
    string? Language = null,
    Guid? ActiveTaskId = null);

public sealed record WorkspaceDraftFileDto(
    string Path,
    string Content,
    string Language,
    DateTimeOffset UpdatedAt);

public sealed record WorkspaceDraftLoadResponse(
    Guid ScenarioId,
    string ScenarioCode,
    bool HasDraft,
    string Language,
    DateTimeOffset? UpdatedAt,
    IReadOnlyList<WorkspaceDraftFileDto> Files);

public sealed record WorkspaceDraftSaveResponse(
    bool Saved,
    string Status,
    string ScenarioCode,
    int SavedFileCount,
    DateTimeOffset UpdatedAt,
    TeamUpdateNotificationDto? TeamUpdate = null,
    SimulationTaskDto? TaskUpdate = null,
    bool AutoResumed = false);

public sealed record WorkspaceDraftResetResponse(
    bool Reset,
    string Status,
    string ScenarioCode,
    int DeletedCount,
    DateTimeOffset UpdatedAt);
