namespace devex.Models;

public sealed record WorkspaceFileDto(
    string VirtualPath,
    string Content,
    bool IsReadOnly,
    bool IsEntryPoint,
    int SortOrder);

public sealed record CodeFileInput(
    string Path,
    string Content);

public sealed record CodeRunRequest(
    IReadOnlyList<CodeFileInput> Files);

public sealed record CompilerDiagnosticDto(
    string File,
    int Line,
    int Column,
    string Code,
    string Severity,
    string Message);

public sealed record CodeRunResponse(
    bool Success,
    bool Compiled,
    bool TimedOut,
    bool MemoryExceeded,
    int ExitCode,
    string Stdout,
    string Stderr,
    IReadOnlyList<CompilerDiagnosticDto> Diagnostics,
    long CompileMs,
    long ExecutionMs,
    string Backend,
    bool Cached,
    TeamUpdateNotificationDto? TeamUpdate = null);

public sealed record TestCaseMetadataDto(
    string Id,
    string Name,
    string Category);

public sealed record TestCaseResultDto(
    string Id,
    string Name,
    string Category,
    bool Passed,
    long DurationMs,
    string? Message);

public sealed record TestRunResponse(
    bool Success,
    bool Compiled,
    bool TimedOut,
    bool MemoryExceeded,
    int PassedCount,
    int FailedCount,
    int TotalCount,
    IReadOnlyList<TestCaseResultDto> Tests,
    IReadOnlyList<CompilerDiagnosticDto> Diagnostics,
    string Stdout,
    string Stderr,
    long CompileMs,
    long ExecutionMs,
    string Backend,
    bool Cached,
    TeamUpdateNotificationDto? TeamUpdate = null);

public sealed record ExecutionStatusDto(
    string ConfiguredMode,
    string ActiveBackend,
    bool DockerAvailable,
    int ExecutionTimeoutSeconds,
    int MemoryLimitMb,
    int MaxConcurrentExecutions,
    int MaxQueueLength,
    int QueuedRequests,
    int ActiveExecutions);

public sealed record WorkspaceBootstrapResponse(
    ScenarioDetailDto Scenario,
    IReadOnlyList<WorkspaceFileDto> Files,
    IReadOnlyList<TestCaseMetadataDto> Tests,
    ExecutionStatusDto ExecutionStatus);

public sealed record WorkspaceViewModel(
    ScenarioDetailDto Scenario,
    IReadOnlyList<WorkspaceFileDto> Files,
    IReadOnlyList<TestCaseMetadataDto> Tests,
    ExecutionStatusDto ExecutionStatus,
    string PlayerName,
    string UserId,
    int UnreadTeamUpdatesCount = 0,
    int SubmissionCount = 0,
    string? PullRequestStatus = null,
    bool IsPreviewMode = false,
    TaskBoardProgressDto? TaskProgress = null);
