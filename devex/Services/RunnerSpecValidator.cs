using System.Text;
using System.Text.RegularExpressions;
using devex.Models;
using Microsoft.Extensions.Options;

namespace devex.Services;

/// <summary>
/// Formal base .NET 11 &amp; C# isolated runner specification and static alignment validator
/// (Spec: FR-14, FR-16, FR-18, R-01). Ensures authored scenarios, starter code, and test suites
/// conform to the sandbox contract before publishing.
/// </summary>
public sealed partial class RunnerSpecValidator : IRunnerSpecValidator
{
    public const string SupportedTargetFramework = "net11.0";
    public const string SupportedLanguage = "C# (.NET 11)";
    public const string SupportedFrameworkReference = "Microsoft.AspNetCore.App";
    public const int HardMaxTimeoutSeconds = 5;
    public const int HardMaxMemoryLimitMb = 256;

    private readonly CodeExecutionOptions _options;
    private readonly ICodeExecutionService _executionService;

    public RunnerSpecValidator(
        IOptions<CodeExecutionOptions> options,
        ICodeExecutionService executionService)
    {
        _options = options.Value;
        _executionService = executionService;
    }

    public RunnerEnvironmentSpecDto GetEnvironmentSpec()
    {
        var liveStatus = _executionService.GetStatus();
        return new RunnerEnvironmentSpecDto(
            TargetFramework: SupportedTargetFramework,
            Language: SupportedLanguage,
            FrameworkReference: SupportedFrameworkReference,
            DockerImage: _options.DockerImage,
            ConfiguredMode: liveStatus.ConfiguredMode,
            ActiveBackend: liveStatus.ActiveBackend,
            DockerAvailable: liveStatus.DockerAvailable,
            MaxTimeoutSeconds: Math.Clamp(_options.ExecutionTimeoutSeconds, 1, HardMaxTimeoutSeconds),
            CompileTimeoutSeconds: _options.CompileTimeoutSeconds,
            MaxMemoryLimitMb: Math.Min(_options.MemoryLimitMb, HardMaxMemoryLimitMb),
            MaxCpuLimit: _options.CpuLimit,
            PidsLimit: _options.PidsLimit,
            MaxFileCount: _options.MaxFileCount,
            MaxTotalCodeBytes: _options.MaxTotalCodeBytes,
            NetworkDisabled: true,
            HarnessNamespace: "DevEx.TestHarness",
            TestSuiteContract: "public static class ScenarioTests { public static IReadOnlyList<DevExTestCase> GetTests() => [...]; }",
            SampleRunnerContract: "public static class ScenarioEntry { public static void Run() { ... } }");
    }

    public ScenarioRunnerSpecDto DefaultRunnerSpec() => new(
        TargetFramework: SupportedTargetFramework,
        TimeoutSeconds: Math.Clamp(_options.ExecutionTimeoutSeconds, 1, HardMaxTimeoutSeconds),
        MemoryLimitMb: Math.Min(_options.MemoryLimitMb, HardMaxMemoryLimitMb),
        CpuLimit: _options.CpuLimit,
        NetworkDisabled: true);

    public (bool Aligned, IReadOnlyList<RunnerAlignmentIssueDto> Issues, IReadOnlyList<TestCaseMetadataDto> ParsedTests)
        ValidateAlignment(
            IReadOnlyList<ScenarioStarterFileAuthoringDto>? starterFiles,
            string? testSuiteSource,
            string? sampleRunnerSource,
            ScenarioRunnerSpecDto? runnerSpec)
    {
        var issues = new List<RunnerAlignmentIssueDto>();
        var files = starterFiles ?? [];

        // 1. Runner spec bounds (R-01)
        var effectiveSpec = runnerSpec ?? DefaultRunnerSpec();
        if (!string.Equals(effectiveSpec.TargetFramework, SupportedTargetFramework, StringComparison.OrdinalIgnoreCase))
        {
            issues.Add(new("error", "RUNNER_TFM", $"Only '{SupportedTargetFramework}' is supported by the isolated .NET/C# runner (FR-18)."));
        }

        if (effectiveSpec.TimeoutSeconds < 1 || effectiveSpec.TimeoutSeconds > HardMaxTimeoutSeconds)
        {
            issues.Add(new("error", "RUNNER_TIMEOUT", $"Execution timeout must be between 1 and {HardMaxTimeoutSeconds} seconds (R-01)."));
        }

        if (effectiveSpec.MemoryLimitMb < 64 || effectiveSpec.MemoryLimitMb > HardMaxMemoryLimitMb)
        {
            issues.Add(new("error", "RUNNER_MEMORY", $"Memory limit must be between 64 MB and {HardMaxMemoryLimitMb} MB (FR-16)."));
        }

        if (!effectiveSpec.NetworkDisabled)
        {
            issues.Add(new("error", "RUNNER_NETWORK", "Isolated runner containers must keep outbound network access disabled (--network=none)."));
        }

        // 2. Starter files contract
        if (files.Count == 0)
        {
            issues.Add(new("error", "FILES_EMPTY", "Add at least one C# starter file (.cs)."));
        }
        else if (files.Count > _options.MaxFileCount)
        {
            issues.Add(new("error", "FILES_LIMIT", $"Starter files exceed the runner limit of {_options.MaxFileCount} files."));
        }

        var seenPaths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        long totalBytes = 0;
        var editableCount = 0;
        var entryPointCount = 0;

        foreach (var file in files)
        {
            var path = (file.VirtualPath ?? string.Empty).Replace('\\', '/').Trim().TrimStart('/');
            if (string.IsNullOrWhiteSpace(path))
            {
                issues.Add(new("error", "FILE_PATH_EMPTY", "Every starter file must have a relative virtual path (e.g., Services/Calculator.cs)."));
                continue;
            }

            if (path.Contains("..", StringComparison.Ordinal) || Path.IsPathRooted(path))
            {
                issues.Add(new("error", "FILE_PATH_UNSAFE", $"File path '{path}' cannot be absolute or contain '..'."));
            }

            if (!path.EndsWith(".cs", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new("error", "FILE_EXT", $"File '{path}' must use the .cs extension (FR-18)."));
            }

            if (path.StartsWith("__DevExHarness/", StringComparison.OrdinalIgnoreCase))
            {
                issues.Add(new("error", "FILE_RESERVED", $"Path '{path}' uses reserved harness prefix '__DevExHarness/'."));
            }

            if (!seenPaths.Add(path))
            {
                issues.Add(new("error", "FILE_DUPLICATE", $"Duplicate starter file path '{path}'."));
            }

            if (!file.IsReadOnly) editableCount++;
            if (file.IsEntryPoint) entryPointCount++;

            var content = file.Content ?? string.Empty;
            totalBytes += Encoding.UTF8.GetByteCount(content);

            if (string.IsNullOrWhiteSpace(content))
            {
                issues.Add(new("warning", "FILE_EMPTY", $"Starter file '{path}' has empty content."));
            }
            else if (ProgramMainRegex().IsMatch(content))
            {
                issues.Add(new("error", "FILE_MAIN_CONFLICT", $"Starter file '{path}' defines a Main() entry point, which conflicts with the DevEx test harness."));
            }

            ScanForSandboxHazards(content, path, issues);
        }

        if (files.Count > 0 && editableCount == 0)
        {
            issues.Add(new("error", "FILES_NO_EDITABLE", "At least one starter file must be editable (not read-only) for learners to modify."));
        }

        if (files.Count > 0 && entryPointCount == 0)
        {
            issues.Add(new("warning", "FILES_NO_ENTRY", "Mark one editable starter file as the Entry Point so it opens first in the editor."));
        }

        if (totalBytes > _options.MaxTotalCodeBytes)
        {
            issues.Add(new("error", "FILES_SIZE", $"Combined starter code ({totalBytes / 1024} KB) exceeds runner cap ({_options.MaxTotalCodeBytes / 1024} KB)."));
        }

        // 3. Test suite contract
        var parsedTests = TestRunnerService.ParseTestMetadataFromSource(testSuiteSource);
        if (string.IsNullOrWhiteSpace(testSuiteSource))
        {
            issues.Add(new("error", "TESTS_MISSING", "Test suite source (Tests.cs) is required so submissions can be evaluated automatically (FR-15)."));
        }
        else
        {
            if (!testSuiteSource.Contains("namespace DevEx.TestHarness", StringComparison.Ordinal))
            {
                issues.Add(new("error", "TESTS_NAMESPACE", "Tests.cs must declare 'namespace DevEx.TestHarness;' to bind with DevExTestRunner."));
            }

            if (!testSuiteSource.Contains("class ScenarioTests", StringComparison.Ordinal)
                || !testSuiteSource.Contains("GetTests()", StringComparison.Ordinal))
            {
                issues.Add(new("error", "TESTS_CONTRACT", "Tests.cs must define 'public static class ScenarioTests' with 'public static IReadOnlyList<DevExTestCase> GetTests()'."));
            }

            if (parsedTests.Count == 0)
            {
                issues.Add(new("error", "TESTS_NONE_PARSED", "No DevExTestCase entries matching new(\"T1\", \"Name\", \"FR-01\", ...) were detected in Tests.cs."));
            }
            else
            {
                var dupIds = parsedTests
                    .GroupBy(t => t.Id, StringComparer.OrdinalIgnoreCase)
                    .Where(g => g.Count() > 1)
                    .Select(g => g.Key)
                    .ToList();
                if (dupIds.Count > 0)
                {
                    issues.Add(new("error", "TESTS_DUPLICATE_ID", $"Duplicate test IDs in Tests.cs: {string.Join(", ", dupIds)}."));
                }
            }

            ScanForSandboxHazards(testSuiteSource, "Tests.cs", issues);
        }

        // 4. Sample runner contract (recommended)
        if (string.IsNullOrWhiteSpace(sampleRunnerSource))
        {
            issues.Add(new("warning", "SAMPLE_MISSING", "SampleRunner.cs is empty. Adding ScenarioEntry.Run() enables the workspace 'Run' button."));
        }
        else
        {
            if (!sampleRunnerSource.Contains("namespace DevEx.TestHarness", StringComparison.Ordinal)
                || !sampleRunnerSource.Contains("class ScenarioEntry", StringComparison.Ordinal)
                || !sampleRunnerSource.Contains("Run()", StringComparison.Ordinal))
            {
                issues.Add(new("error", "SAMPLE_CONTRACT", "SampleRunner.cs must declare 'namespace DevEx.TestHarness', 'public static class ScenarioEntry', and 'public static void Run()'."));
            }

            ScanForSandboxHazards(sampleRunnerSource, "SampleRunner.cs", issues);
        }

        var hasErrors = issues.Any(i => string.Equals(i.Severity, "error", StringComparison.OrdinalIgnoreCase));
        return (!hasErrors, issues, parsedTests);
    }

    private static void ScanForSandboxHazards(string source, string label, List<RunnerAlignmentIssueDto> issues)
    {
        if (source.Contains("Process.Start", StringComparison.Ordinal))
        {
            issues.Add(new("warning", "SANDBOX_PROCESS", $"{label} references Process.Start, which is restricted by PID/sandbox policies in the isolated runner."));
        }

        if (source.Contains("HttpClient", StringComparison.Ordinal) || source.Contains("WebRequest", StringComparison.Ordinal))
        {
            issues.Add(new("warning", "SANDBOX_NETWORK", $"{label} references network I/O, which will fail under --network=none in the Docker runner."));
        }

        if (source.Contains("Thread.Sleep", StringComparison.Ordinal))
        {
            issues.Add(new("warning", "SANDBOX_SLEEP", $"{label} uses Thread.Sleep; keep total runtime well below the 5-second R-01 timeout."));
        }
    }

    [GeneratedRegex(@"\bstatic\s+(?:async\s+)?(?:void|int|Task(?:<int>)?)\s+Main\s*\(", RegexOptions.CultureInvariant)]
    private static partial Regex ProgramMainRegex();
}
