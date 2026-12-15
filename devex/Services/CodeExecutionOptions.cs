namespace devex.Services;

/// <summary>
/// Resource, timeout, and queue guard configuration for isolated C# code execution
/// (Spec: FR-14, FR-16, R-01, R-03).
/// </summary>
public sealed class CodeExecutionOptions
{
    public const string SectionName = "CodeExecution";

    /// <summary>
    /// Execution backend mode: "Auto" (Docker when available, else local fallback if allowed),
    /// "Docker" (strict Docker only), or "Local" (local dotnet subprocess sandbox).
    /// </summary>
    public string Mode { get; set; } = "Auto";

    /// <summary>
    /// Allows falling back to a local isolated dotnet subprocess when Docker daemon is unavailable.
    /// </summary>
    public bool AllowLocalFallback { get; set; } = true;

    /// <summary>
    /// Docker image built from runner/Dockerfile.
    /// </summary>
    public string DockerImage { get; set; } = "devex-csharp-runner:latest";

    /// <summary>
    /// Hard execution timeout in seconds for running compiled learner code (Spec: R-01, max 5s).
    /// </summary>
    public int ExecutionTimeoutSeconds { get; set; } = 5;

    /// <summary>
    /// Maximum compilation timeout in seconds.
    /// </summary>
    public int CompileTimeoutSeconds { get; set; } = 25;

    /// <summary>
    /// Container memory cap in megabytes (Spec: FR-16, R-01).
    /// </summary>
    public int MemoryLimitMb { get; set; } = 256;

    /// <summary>
    /// Container CPU quota (e.g. "0.5").
    /// </summary>
    public string CpuLimit { get; set; } = "0.5";

    /// <summary>
    /// Maximum processes/threads inside container (fork-bomb guard).
    /// </summary>
    public int PidsLimit { get; set; } = 64;

    /// <summary>
    /// Maximum concurrent code executions (Spec: R-03).
    /// </summary>
    public int MaxConcurrentExecutions { get; set; } = 2;

    /// <summary>
    /// Maximum queued requests waiting for an execution slot before returning HTTP 429 (Spec: R-03).
    /// </summary>
    public int MaxQueueLength { get; set; } = 10;

    /// <summary>
    /// Maximum stdout/stderr bytes captured per run.
    /// </summary>
    public int MaxOutputBytes { get; set; } = 65_536;

    /// <summary>
    /// Maximum number of source files accepted per execution request.
    /// </summary>
    public int MaxFileCount { get; set; } = 12;

    /// <summary>
    /// Maximum combined source size in bytes per request.
    /// </summary>
    public int MaxTotalCodeBytes { get; set; } = 131_072;

    /// <summary>
    /// Cache TTL in seconds for identical compilation/execution inputs (Spec: R-03).
    /// </summary>
    public int ResultCacheTtlSeconds { get; set; } = 60;
}
