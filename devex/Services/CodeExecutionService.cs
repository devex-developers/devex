using System.Collections.Concurrent;
using System.Diagnostics;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using devex.Models;
using Microsoft.Extensions.Options;

namespace devex.Services;

public sealed class ExecutionQueueFullException(string message) : Exception(message);
public sealed class ExecutionBackendUnavailableException(string message) : Exception(message);
public sealed class InvalidCodeSubmissionException(string message) : Exception(message);

/// <summary>
/// Isolated C# compilation and execution service with Docker sandboxing,
/// 5-second timeout enforcement, memory/CPU/PID caps, bounded queue management,
/// and content-addressed result caching (Spec: FR-14, FR-16, FR-18, R-01, R-03).
/// </summary>
public sealed partial class CodeExecutionService : ICodeExecutionService, IDisposable
{
    private const string RunStartMarker = "===DEVEX_RUN_START===";
    private const int MaxCacheEntries = 128;

    private static readonly string RunnerProjectTemplate = """
        <Project Sdk="Microsoft.NET.Sdk">
          <PropertyGroup>
            <OutputType>Exe</OutputType>
            <TargetFramework>net11.0</TargetFramework>
            <ImplicitUsings>enable</ImplicitUsings>
            <Nullable>enable</Nullable>
            <TreatWarningsAsErrors>false</TreatWarningsAsErrors>
            <EnableDefaultCompileItems>true</EnableDefaultCompileItems>
            <RestoreSources></RestoreSources>
            <RestoreIgnoreFailedSources>true</RestoreIgnoreFailedSources>
          </PropertyGroup>
          <ItemGroup>
            <FrameworkReference Include="Microsoft.AspNetCore.App" />
          </ItemGroup>
        </Project>
        """;

    private readonly CodeExecutionOptions _options;
    private readonly ILogger<CodeExecutionService> _logger;
    private readonly SemaphoreSlim _concurrencyGate;
    private readonly ConcurrentDictionary<string, CachedExecutionEntry> _cache = new(StringComparer.Ordinal);

    private int _queuedRequests;
    private int _activeExecutions;
    private DateTimeOffset _dockerCheckExpiresAt = DateTimeOffset.MinValue;
    private bool _dockerAvailable;
    private readonly object _dockerCheckLock = new();

    public CodeExecutionService(
        IOptions<CodeExecutionOptions> options,
        ILogger<CodeExecutionService> logger)
    {
        _options = options.Value;
        _logger = logger;
        var maxConcurrent = Math.Max(1, _options.MaxConcurrentExecutions);
        _concurrencyGate = new SemaphoreSlim(maxConcurrent, maxConcurrent);
    }

    public ExecutionStatusDto GetStatus()
    {
        var dockerReady = IsDockerAvailable();
        var activeBackend = ResolveBackendName(dockerReady);
        return new ExecutionStatusDto(
            ConfiguredMode: _options.Mode,
            ActiveBackend: activeBackend,
            DockerAvailable: dockerReady,
            ExecutionTimeoutSeconds: Math.Clamp(_options.ExecutionTimeoutSeconds, 1, 5),
            MemoryLimitMb: _options.MemoryLimitMb,
            MaxConcurrentExecutions: _options.MaxConcurrentExecutions,
            MaxQueueLength: _options.MaxQueueLength,
            QueuedRequests: Volatile.Read(ref _queuedRequests),
            ActiveExecutions: Volatile.Read(ref _activeExecutions));
    }

    /// <summary>
    /// Compiles and executes a set of C# source files (learner files + harness files)
    /// inside an isolated sandbox with bounded queue and result caching.
    /// </summary>
    public async Task<CodeRunResponse> ExecuteAsync(
        string cacheScope,
        IReadOnlyList<CodeFileInput> learnerFiles,
        IReadOnlyList<CodeFileInput> harnessFiles,
        CancellationToken ct)
    {
        var normalizedLearnerFiles = ValidateAndNormalizeFiles(learnerFiles);
        var normalizedHarnessFiles = harnessFiles
            .Select(f => new CodeFileInput(NormalizeVirtualPath(f.Path), f.Content ?? string.Empty))
            .ToList();

        var cacheKey = ComputeCacheKey(cacheScope, normalizedLearnerFiles, normalizedHarnessFiles);
        if (TryGetCached(cacheKey, out var cached))
        {
            return cached with { Cached = true };
        }

        // Enforce bounded queue limit (R-03)
        var currentQueued = Interlocked.Increment(ref _queuedRequests);
        if (currentQueued > Math.Max(1, _options.MaxQueueLength))
        {
            Interlocked.Decrement(ref _queuedRequests);
            throw new ExecutionQueueFullException(
                $"Execution queue is at capacity ({_options.MaxQueueLength} pending requests). Please retry in a few seconds.");
        }

        var acquired = false;
        try
        {
            await _concurrencyGate.WaitAsync(ct);
            acquired = true;
            Interlocked.Decrement(ref _queuedRequests);
            Interlocked.Increment(ref _activeExecutions);

            // Re-check cache after waiting in queue
            if (TryGetCached(cacheKey, out cached))
            {
                return cached with { Cached = true };
            }

            var dockerReady = IsDockerAvailable();
            var backend = ResolveBackendName(dockerReady);

            if (backend == "unavailable")
            {
                throw new ExecutionBackendUnavailableException(
                    "Docker execution daemon is unavailable and local fallback is disabled.");
            }

            var allFiles = new List<CodeFileInput>(normalizedLearnerFiles.Count + normalizedHarnessFiles.Count);
            allFiles.AddRange(normalizedLearnerFiles);
            allFiles.AddRange(normalizedHarnessFiles);

            var result = backend == "docker"
                ? await ExecuteInDockerAsync(allFiles, ct)
                : await ExecuteLocallyAsync(allFiles, ct);

            StoreCache(cacheKey, result);
            return result;
        }
        finally
        {
            if (acquired)
            {
                Interlocked.Decrement(ref _activeExecutions);
                _concurrencyGate.Release();
            }
            else
            {
                Interlocked.Decrement(ref _queuedRequests);
            }
        }
    }

    private string ResolveBackendName(bool dockerReady)
    {
        var mode = (_options.Mode ?? "Auto").Trim();
        if (mode.Equals("Docker", StringComparison.OrdinalIgnoreCase))
        {
            return dockerReady ? "docker" : "unavailable";
        }

        if (mode.Equals("Local", StringComparison.OrdinalIgnoreCase))
        {
            return "local-sandbox";
        }

        // Auto mode: prefer Docker, optionally fall back to local isolated dotnet subprocess
        if (dockerReady)
        {
            return "docker";
        }

        return _options.AllowLocalFallback ? "local-sandbox" : "unavailable";
    }

    private bool IsDockerAvailable()
    {
        var now = DateTimeOffset.UtcNow;
        lock (_dockerCheckLock)
        {
            if (now < _dockerCheckExpiresAt)
            {
                return _dockerAvailable;
            }
        }

        var available = ProbeDockerDaemon();
        lock (_dockerCheckLock)
        {
            _dockerAvailable = available;
            _dockerCheckExpiresAt = DateTimeOffset.UtcNow.AddSeconds(30);
        }

        return available;
    }

    private bool ProbeDockerDaemon()
    {
        try
        {
            using var proc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "docker",
                    Arguments = $"image inspect {_options.DockerImage}",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };

            if (!proc.Start())
            {
                return false;
            }

            if (!proc.WaitForExit(2000))
            {
                try { proc.Kill(entireProcessTree: true); } catch { /* ignore */ }
                return false;
            }

            return proc.ExitCode == 0;
        }
        catch
        {
            return false;
        }
    }

    private async Task<CodeRunResponse> ExecuteInDockerAsync(
        IReadOnlyList<CodeFileInput> files,
        CancellationToken ct)
    {
        var tempDir = CreateWorkspaceTempDir(files, includeProjectFile: false);
        var containerName = $"devex-run-{Guid.NewGuid():N}";
        var timeoutSeconds = Math.Clamp(_options.ExecutionTimeoutSeconds, 1, 5);
        var compileTimeoutSeconds = Math.Clamp(_options.CompileTimeoutSeconds, 5, 45);
        var totalWallTimeout = TimeSpan.FromSeconds(timeoutSeconds + compileTimeoutSeconds + 5);

        try
        {
            var args = new List<string>
            {
                "run", "--rm",
                "--name", containerName,
                "--network=none",
                "--read-only",
                "--tmpfs", "/tmp:rw,nosuid,size=128m",
                $"--memory={_options.MemoryLimitMb}m",
                $"--memory-swap={_options.MemoryLimitMb}m",
                $"--cpus={_options.CpuLimit}",
                $"--pids-limit={_options.PidsLimit}",
                "--cap-drop=ALL",
                "--security-opt=no-new-privileges",
                "-e", $"DEVEX_TIMEOUT_SECONDS={timeoutSeconds}",
                "-e", $"DEVEX_COMPILE_TIMEOUT_SECONDS={compileTimeoutSeconds}",
                "-v", $"{tempDir}:/workspace:ro",
                _options.DockerImage
            };

            var sw = Stopwatch.StartNew();
            var procResult = await RunProcessAsync("docker", args, workingDirectory: tempDir, totalWallTimeout, ct);
            sw.Stop();

            if (procResult.TimedOut)
            {
                TryForceRemoveDockerContainer(containerName);
            }

            var rawStdout = procResult.Stdout;
            var markerIdx = rawStdout.IndexOf(RunStartMarker, StringComparison.Ordinal);

            if (markerIdx < 0)
            {
                // Failed during compilation before run phase started
                var compileOutput = CombineOutput(rawStdout, procResult.Stderr);
                var diagnostics = ParseCompilerDiagnostics(compileOutput, "/tmp/build/");
                return new CodeRunResponse(
                    Success: false,
                    Compiled: false,
                    TimedOut: procResult.TimedOut,
                    MemoryExceeded: procResult.ExitCode == 137 && !procResult.TimedOut,
                    ExitCode: procResult.ExitCode,
                    Stdout: string.Empty,
                    Stderr: procResult.TimedOut
                        ? $"Compilation timed out after {compileTimeoutSeconds}s."
                        : CleanDiagnosticPaths(compileOutput, "/tmp/build/"),
                    Diagnostics: diagnostics,
                    CompileMs: sw.ElapsedMilliseconds,
                    ExecutionMs: 0,
                    Backend: "docker",
                    Cached: false);
            }

            var buildPart = rawStdout[..markerIdx];
            var runStdout = rawStdout[(markerIdx + RunStartMarker.Length)..].TrimStart('\r', '\n');
            var warnings = ParseCompilerDiagnostics(buildPart, "/tmp/build/");
            var timedOut = procResult.TimedOut || procResult.ExitCode == 124 || procResult.ExitCode == 137;
            var memoryExceeded = procResult.ExitCode == 137 && !procResult.TimedOut && sw.ElapsedMilliseconds < timeoutSeconds * 900;

            var stderr = procResult.Stderr;
            if (timedOut && !memoryExceeded)
            {
                stderr = string.IsNullOrWhiteSpace(stderr)
                    ? $"Execution timed out after {timeoutSeconds}s (FR-16 / R-01 limit)."
                    : $"{stderr}\nExecution timed out after {timeoutSeconds}s (FR-16 / R-01 limit).";
            }
            else if (memoryExceeded)
            {
                stderr = string.IsNullOrWhiteSpace(stderr)
                    ? $"Execution exceeded memory limit ({_options.MemoryLimitMb} MB)."
                    : $"{stderr}\nExecution exceeded memory limit ({_options.MemoryLimitMb} MB).";
            }

            return new CodeRunResponse(
                Success: !timedOut && !memoryExceeded && procResult.ExitCode == 0,
                Compiled: true,
                TimedOut: timedOut && !memoryExceeded,
                MemoryExceeded: memoryExceeded,
                ExitCode: procResult.ExitCode,
                Stdout: runStdout,
                Stderr: stderr,
                Diagnostics: warnings,
                CompileMs: 0,
                ExecutionMs: sw.ElapsedMilliseconds,
                Backend: "docker",
                Cached: false);
        }
        finally
        {
            TryDeleteDirectory(tempDir);
        }
    }

    private async Task<CodeRunResponse> ExecuteLocallyAsync(
        IReadOnlyList<CodeFileInput> files,
        CancellationToken ct)
    {
        var tempDir = CreateWorkspaceTempDir(files, includeProjectFile: true);
        var outDir = Path.Combine(tempDir, "_out");
        Directory.CreateDirectory(outDir);

        var timeoutSeconds = Math.Clamp(_options.ExecutionTimeoutSeconds, 1, 5);
        var compileTimeoutSeconds = Math.Clamp(_options.CompileTimeoutSeconds, 5, 45);

        try
        {
            // Step 1: Compile with dotnet build
            var buildSw = Stopwatch.StartNew();
            var buildArgs = new List<string>
            {
                "build",
                Path.Combine(tempDir, "Runner.csproj"),
                "-c", "Release",
                "-o", outDir,
                "--nologo",
                "-v", "quiet",
                "-p:UseSharedCompilation=false"
            };

            var buildResult = await RunProcessAsync(
                "dotnet",
                buildArgs,
                workingDirectory: tempDir,
                TimeSpan.FromSeconds(compileTimeoutSeconds),
                ct);
            buildSw.Stop();

            var combinedBuildOutput = CombineOutput(buildResult.Stdout, buildResult.Stderr);
            var diagnostics = ParseCompilerDiagnostics(combinedBuildOutput, tempDir);

            if (buildResult.TimedOut || buildResult.ExitCode != 0)
            {
                return new CodeRunResponse(
                    Success: false,
                    Compiled: false,
                    TimedOut: buildResult.TimedOut,
                    MemoryExceeded: false,
                    ExitCode: buildResult.ExitCode,
                    Stdout: string.Empty,
                    Stderr: buildResult.TimedOut
                        ? $"Compilation timed out after {compileTimeoutSeconds}s."
                        : CleanDiagnosticPaths(combinedBuildOutput, tempDir),
                    Diagnostics: diagnostics,
                    CompileMs: buildSw.ElapsedMilliseconds,
                    ExecutionMs: 0,
                    Backend: "local-sandbox",
                    Cached: false);
            }

            // Step 2: Execute compiled assembly with strict 5-second timeout (FR-16 / R-01)
            var dllPath = Path.Combine(outDir, "Runner.dll");
            var runSw = Stopwatch.StartNew();
            var runResult = await RunProcessAsync(
                "dotnet",
                [dllPath],
                workingDirectory: outDir,
                TimeSpan.FromSeconds(timeoutSeconds),
                ct);
            runSw.Stop();

            var stderr = runResult.Stderr;
            if (runResult.TimedOut)
            {
                stderr = string.IsNullOrWhiteSpace(stderr)
                    ? $"Execution timed out after {timeoutSeconds}s (FR-16 / R-01 limit)."
                    : $"{stderr}\nExecution timed out after {timeoutSeconds}s (FR-16 / R-01 limit).";
            }

            return new CodeRunResponse(
                Success: !runResult.TimedOut && runResult.ExitCode == 0,
                Compiled: true,
                TimedOut: runResult.TimedOut,
                MemoryExceeded: false,
                ExitCode: runResult.ExitCode,
                Stdout: runResult.Stdout,
                Stderr: stderr,
                Diagnostics: diagnostics,
                CompileMs: buildSw.ElapsedMilliseconds,
                ExecutionMs: runSw.ElapsedMilliseconds,
                Backend: "local-sandbox",
                Cached: false);
        }
        finally
        {
            TryDeleteDirectory(tempDir);
        }
    }

    private IReadOnlyList<CodeFileInput> ValidateAndNormalizeFiles(IReadOnlyList<CodeFileInput>? files)
    {
        if (files is null || files.Count == 0)
        {
            throw new InvalidCodeSubmissionException("At least one C# (.cs) source file is required.");
        }

        if (files.Count > _options.MaxFileCount)
        {
            throw new InvalidCodeSubmissionException($"Too many files submitted (max {_options.MaxFileCount}).");
        }

        var normalized = new List<CodeFileInput>(files.Count);
        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long totalBytes = 0;

        foreach (var file in files)
        {
            var path = NormalizeVirtualPath(file.Path);
            if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidCodeSubmissionException(
                    $"Only C# (.cs) files are supported (FR-18). Rejected: '{file.Path}'.");
            }

            if (!seenPaths.Add(path))
            {
                throw new InvalidCodeSubmissionException($"Duplicate file path: '{path}'.");
            }

            var content = file.Content ?? string.Empty;
            totalBytes += Encoding.UTF8.GetByteCount(content);
            if (totalBytes > _options.MaxTotalCodeBytes)
            {
                throw new InvalidCodeSubmissionException(
                    $"Submitted code exceeds the maximum allowed size of {_options.MaxTotalCodeBytes / 1024} KB.");
            }

            normalized.Add(new CodeFileInput(path, content));
        }

        return normalized;
    }

    private static string NormalizeVirtualPath(string rawPath)
    {
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            throw new InvalidCodeSubmissionException("File path cannot be empty.");
        }

        var cleaned = rawPath.Replace('\\', '/').Trim().TrimStart('/');
        if (cleaned.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(cleaned))
        {
            throw new InvalidCodeSubmissionException($"Invalid file path: '{rawPath}'.");
        }

        var segments = cleaned.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (segments.Length == 0 || segments.Any(s => s is "." or ".." || s.IndexOfAny([':', '*', '?', '"', '<', '>', '|']) >= 0))
        {
            throw new InvalidCodeSubmissionException($"Invalid file path: '{rawPath}'.");
        }

        return string.Join('/', segments);
    }

    private static string CreateWorkspaceTempDir(IReadOnlyList<CodeFileInput> files, bool includeProjectFile)
    {
        var tempDir = Path.Combine(Path.GetTempPath(), "devex-sandbox", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        if (includeProjectFile)
        {
            File.WriteAllText(Path.Combine(tempDir, "Runner.csproj"), RunnerProjectTemplate, Encoding.UTF8);
        }

        foreach (var file in files)
        {
            var targetPath = Path.Combine(tempDir, file.Path.Replace('/', Path.DirectorySeparatorChar));
            var parent = Path.GetDirectoryName(targetPath);
            if (!string.IsNullOrEmpty(parent))
            {
                Directory.CreateDirectory(parent);
            }

            File.WriteAllText(targetPath, file.Content, Encoding.UTF8);
        }

        return tempDir;
    }

    private async Task<ProcessRunResult> RunProcessAsync(
        string fileName,
        IReadOnlyList<string> arguments,
        string workingDirectory,
        TimeSpan timeout,
        CancellationToken ct)
    {
        var psi = new ProcessStartInfo
        {
            FileName = fileName,
            WorkingDirectory = workingDirectory,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            CreateNoWindow = true
        };

        psi.Environment["DOTNET_CLI_TELEMETRY_OPTOUT"] = "1";
        psi.Environment["DOTNET_SKIP_FIRST_TIME_EXPERIENCE"] = "1";
        psi.Environment["DOTNET_NOLOGO"] = "1";

        foreach (var arg in arguments)
        {
            psi.ArgumentList.Add(arg);
        }

        using var process = new Process { StartInfo = psi };
        process.Start();

        var maxBytes = Math.Max(4096, _options.MaxOutputBytes);
        var stdoutTask = ReadBoundedAsync(process.StandardOutput, maxBytes);
        var stderrTask = ReadBoundedAsync(process.StandardError, maxBytes);

        using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeoutCts.CancelAfter(timeout);

        var timedOut = false;
        try
        {
            await process.WaitForExitAsync(timeoutCts.Token);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            timedOut = true;
            try
            {
                process.Kill(entireProcessTree: true);
            }
            catch
            {
                // Process may have already exited.
            }
        }

        var stdout = await stdoutTask;
        var stderr = await stderrTask;
        var exitCode = timedOut ? 124 : process.ExitCode;

        return new ProcessRunResult(exitCode, timedOut, stdout, stderr);
    }

    private static async Task<string> ReadBoundedAsync(StreamReader reader, int maxChars)
    {
        var sb = new StringBuilder();
        var buffer = new char[2048];
        var truncated = false;

        while (true)
        {
            var read = await reader.ReadAsync(buffer, 0, buffer.Length);
            if (read <= 0)
            {
                break;
            }

            if (sb.Length < maxChars)
            {
                var toAppend = Math.Min(read, maxChars - sb.Length);
                sb.Append(buffer, 0, toAppend);
                if (toAppend < read)
                {
                    truncated = true;
                }
            }
            else
            {
                truncated = true;
            }
        }

        if (truncated)
        {
            sb.Append("\n... [output truncated]");
        }

        return sb.ToString();
    }

    private void TryForceRemoveDockerContainer(string containerName)
    {
        try
        {
            using var killProc = new Process
            {
                StartInfo = new ProcessStartInfo
                {
                    FileName = "docker",
                    Arguments = $"rm -f {containerName}",
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    CreateNoWindow = true
                }
            };
            killProc.Start();
            killProc.WaitForExit(3000);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to force-remove timed-out Docker container {ContainerName}", containerName);
        }
    }

    private void TryDeleteDirectory(string path)
    {
        try
        {
            if (Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch (Exception ex)
        {
            _logger.LogDebug(ex, "Failed to clean up sandbox temp directory {TempDir}", path);
        }
    }

    private static string CombineOutput(string stdout, string stderr)
    {
        if (string.IsNullOrWhiteSpace(stderr)) return stdout.Trim();
        if (string.IsNullOrWhiteSpace(stdout)) return stderr.Trim();
        return $"{stdout.Trim()}\n{stderr.Trim()}";
    }

    private static string CleanDiagnosticPaths(string text, string rootPrefix)
    {
        if (string.IsNullOrEmpty(text)) return string.Empty;
        var trimmed = rootPrefix.TrimEnd(Path.DirectorySeparatorChar, '/');
        var normalizedPrefix = trimmed + Path.DirectorySeparatorChar;
        var unixPrefix = trimmed + "/";
        var macPrivatePrefix = "/private" + unixPrefix;
        return text
            .Replace(macPrivatePrefix, string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(normalizedPrefix, string.Empty, StringComparison.OrdinalIgnoreCase)
            .Replace(unixPrefix, string.Empty, StringComparison.OrdinalIgnoreCase);
    }

    private static IReadOnlyList<CompilerDiagnosticDto> ParseCompilerDiagnostics(string output, string rootPrefix)
    {
        if (string.IsNullOrWhiteSpace(output))
        {
            return [];
        }

        var diagnostics = new List<CompilerDiagnosticDto>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var cleanedOutput = CleanDiagnosticPaths(output, rootPrefix);

        foreach (var rawLine in cleanedOutput.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var line = rawLine.Trim();
            var match = MsBuildDiagnosticRegex().Match(line);
            if (!match.Success)
            {
                continue;
            }

            var file = match.Groups["file"].Value.Replace('\\', '/').Trim();
            var lineNo = int.TryParse(match.Groups["line"].Value, out var l) ? l : 1;
            var colNo = int.TryParse(match.Groups["col"].Value, out var c) ? c : 1;
            var severity = match.Groups["severity"].Value.ToLowerInvariant();
            var code = match.Groups["code"].Value;
            var message = match.Groups["msg"].Value.Trim();

            // Strip trailing "[.../Runner.csproj]" project suffix from MSBuild lines
            var projIdx = message.LastIndexOf(" [", StringComparison.Ordinal);
            if (projIdx > 0 && message.EndsWith(".csproj]", StringComparison.OrdinalIgnoreCase))
            {
                message = message[..projIdx].Trim();
            }

            var dedupeKey = $"{file}:{lineNo}:{colNo}:{code}:{message}";
            if (seen.Add(dedupeKey))
            {
                diagnostics.Add(new CompilerDiagnosticDto(file, lineNo, colNo, code, severity, message));
            }
        }

        return diagnostics;
    }

    private static string ComputeCacheKey(
        string scope,
        IReadOnlyList<CodeFileInput> learnerFiles,
        IReadOnlyList<CodeFileInput> harnessFiles)
    {
        using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        sha.AppendData(Encoding.UTF8.GetBytes(scope));

        foreach (var file in learnerFiles.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase))
        {
            sha.AppendData(Encoding.UTF8.GetBytes($"\0L:{file.Path}\0{file.Content}"));
        }

        foreach (var file in harnessFiles.OrderBy(f => f.Path, StringComparer.OrdinalIgnoreCase))
        {
            sha.AppendData(Encoding.UTF8.GetBytes($"\0H:{file.Path}\0{file.Content}"));
        }

        return Convert.ToHexString(sha.GetHashAndReset());
    }

    private bool TryGetCached(string key, out CodeRunResponse result)
    {
        if (_options.ResultCacheTtlSeconds <= 0)
        {
            result = default!;
            return false;
        }

        if (_cache.TryGetValue(key, out var entry))
        {
            if (DateTimeOffset.UtcNow <= entry.ExpiresAt)
            {
                result = entry.Response;
                return true;
            }

            _cache.TryRemove(key, out _);
        }

        result = default!;
        return false;
    }

    private void StoreCache(string key, CodeRunResponse response)
    {
        if (_options.ResultCacheTtlSeconds <= 0)
        {
            return;
        }

        if (_cache.Count >= MaxCacheEntries)
        {
            var now = DateTimeOffset.UtcNow;
            foreach (var kv in _cache)
            {
                if (kv.Value.ExpiresAt <= now)
                {
                    _cache.TryRemove(kv.Key, out _);
                }
            }

            if (_cache.Count >= MaxCacheEntries)
            {
                _cache.Clear();
            }
        }

        _cache[key] = new CachedExecutionEntry(
            response,
            DateTimeOffset.UtcNow.AddSeconds(_options.ResultCacheTtlSeconds));
    }

    public void Dispose()
    {
        _concurrencyGate.Dispose();
    }

    [GeneratedRegex(@"^(?<file>.+?)\((?<line>\d+),(?<col>\d+)\):\s+(?<severity>error|warning)\s+(?<code>[A-Z]+\d+):\s+(?<msg>.+)$", RegexOptions.IgnoreCase)]
    private static partial Regex MsBuildDiagnosticRegex();

    private sealed record ProcessRunResult(int ExitCode, bool TimedOut, string Stdout, string Stderr);
    private sealed record CachedExecutionEntry(CodeRunResponse Response, DateTimeOffset ExpiresAt);
}
