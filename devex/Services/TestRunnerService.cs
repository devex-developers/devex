using System.Text.Json;
using System.Text.RegularExpressions;
using devex.Models;

namespace devex.Services;

/// <summary>
/// Loads scenario starter packages and predefined unit test suites, then executes
/// learner C# code against them via <see cref="CodeExecutionService"/> (Spec: FR-13, FR-14, FR-15).
/// </summary>
public sealed partial class TestRunnerService : ITestRunnerService
{
    private const string TestResultsPrefix = "DEVEX_TEST_RESULTS_JSON:";

    private static readonly JsonSerializerOptions HarnessJsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    private static readonly string TestHarnessSource = """
        using System.Diagnostics;
        using System.Text.Json;

        namespace DevEx.TestHarness;

        public sealed record DevExTestCase(
            string Id,
            string Name,
            string Category,
            Action Execute);

        public sealed class DevExAssertionException(string message) : Exception(message);

        public static class DevExAssert
        {
            public static void True(bool condition, string message)
            {
                if (!condition)
                {
                    throw new DevExAssertionException($"Assertion failed: {message}");
                }
            }

            public static void Equal<T>(T expected, T actual, string label)
            {
                if (!EqualityComparer<T>.Default.Equals(expected, actual))
                {
                    throw new DevExAssertionException($"{label}: expected <{expected}>, but got <{actual}>.");
                }
            }

            public static void SequenceEqual<T>(IReadOnlyList<T> expected, IReadOnlyList<T> actual, string label)
            {
                if (!expected.SequenceEqual(actual))
                {
                    var expStr = "[" + string.Join(", ", expected) + "]";
                    var actStr = "[" + string.Join(", ", actual) + "]";
                    throw new DevExAssertionException($"{label}: expected {expStr}, but got {actStr}.");
                }
            }

            public static T IsType<T>(object instance, string label)
            {
                if (instance is T typed)
                {
                    return typed;
                }

                throw new DevExAssertionException(
                    $"{label}: expected type <{typeof(T).Name}>, but got <{instance?.GetType().Name ?? "null"}>.");
            }

            public static void Throws<TException>(Action action) where TException : Exception
            {
                try
                {
                    action();
                }
                catch (TException)
                {
                    return;
                }
                catch (Exception ex)
                {
                    throw new DevExAssertionException(
                        $"Expected <{typeof(TException).Name}>, but <{ex.GetType().Name}> was thrown: {ex.Message}");
                }

                throw new DevExAssertionException(
                    $"Expected <{typeof(TException).Name}> to be thrown, but no exception was thrown.");
            }
        }

        public static class DevExTestRunner
        {
            private sealed record TestOutcome(
                string Id,
                string Name,
                string Category,
                bool Passed,
                long DurationMs,
                string? Message);

            public static int RunAll(IReadOnlyList<DevExTestCase> tests)
            {
                var outcomes = new List<TestOutcome>(tests.Count);
                foreach (var test in tests)
                {
                    var sw = Stopwatch.StartNew();
                    try
                    {
                        test.Execute();
                        sw.Stop();
                        outcomes.Add(new TestOutcome(test.Id, test.Name, test.Category, true, sw.ElapsedMilliseconds, null));
                    }
                    catch (DevExAssertionException ex)
                    {
                        sw.Stop();
                        outcomes.Add(new TestOutcome(test.Id, test.Name, test.Category, false, sw.ElapsedMilliseconds, ex.Message));
                    }
                    catch (Exception ex)
                    {
                        sw.Stop();
                        var detail = $"{ex.GetType().Name}: {ex.Message}";
                        outcomes.Add(new TestOutcome(test.Id, test.Name, test.Category, false, sw.ElapsedMilliseconds, detail));
                    }
                }

                var json = JsonSerializer.Serialize(outcomes);
                Console.WriteLine();
                Console.WriteLine("DEVEX_TEST_RESULTS_JSON:" + json);
                return outcomes.All(o => o.Passed) ? 0 : 1;
            }
        }

        public static class Program
        {
            public static int Main()
            {
                return DevExTestRunner.RunAll(ScenarioTests.GetTests());
            }
        }
        """;

    private static readonly string SampleProgramSource = """
        namespace DevEx.TestHarness;

        public static class Program
        {
            public static int Main()
            {
                ScenarioEntry.Run();
                return 0;
            }
        }
        """;

    private readonly ICodeExecutionService _executionService;
    private readonly string _repoRoot;
    private readonly ILogger<TestRunnerService> _logger;

    public TestRunnerService(
        ICodeExecutionService executionService,
        IWebHostEnvironment env,
        ILogger<TestRunnerService> logger)
    {
        _executionService = executionService;
        _logger = logger;
        _repoRoot = ResolveRepoRoot(env.ContentRootPath);
    }

    public IReadOnlyList<WorkspaceFileDto> LoadStarterFiles(ScenarioDetailDto scenario)
    {
        var files = new List<WorkspaceFileDto>();
        if (scenario.StarterFiles.ValueKind != JsonValueKind.Array)
        {
            return files;
        }

        foreach (var item in scenario.StarterFiles.EnumerateArray())
        {
            var virtualPath = GetJsonString(item, "virtualPath");
            var diskSourcePath = GetJsonString(item, "diskSourcePath");
            var inlineContent = item.TryGetProperty("content", out var contentProp) && contentProp.ValueKind == JsonValueKind.String
                ? contentProp.GetString()
                : null;
            var isReadOnly = GetJsonBool(item, "isReadOnly");
            var isEntryPoint = GetJsonBool(item, "isEntryPoint");
            var sortOrder = GetJsonInt(item, "sortOrder");

            if (string.IsNullOrWhiteSpace(virtualPath))
            {
                continue;
            }

            var content = !string.IsNullOrEmpty(inlineContent)
                ? inlineContent
                : LoadDiskFile(diskSourcePath);
            files.Add(new WorkspaceFileDto(virtualPath, content, isReadOnly, isEntryPoint, sortOrder));
        }

        return files
            .OrderBy(f => f.SortOrder)
            .ThenBy(f => f.VirtualPath, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static IReadOnlyList<TestCaseMetadataDto> ParseTestMetadataFromSource(string? testSource)
    {
        if (string.IsNullOrWhiteSpace(testSource))
        {
            return [];
        }

        var list = new List<TestCaseMetadataDto>();
        foreach (Match match in TestCaseDeclarationRegex().Matches(testSource))
        {
            list.Add(new TestCaseMetadataDto(
                match.Groups["id"].Value,
                match.Groups["name"].Value,
                match.Groups["cat"].Value));
        }

        return list;
    }

    public IReadOnlyList<TestCaseMetadataDto> GetScenarioTestMetadata(string scenarioCode)
    {
        var testSource = LoadScenarioAsset(scenarioCode, "Tests.cs");
        return ParseTestMetadataFromSource(testSource);
    }

    public IReadOnlyList<TestCaseMetadataDto> GetScenarioTestMetadata(ScenarioDetailDto scenario)
    {
        var testSource = ResolveTestSuiteSource(scenario);
        return ParseTestMetadataFromSource(testSource);
    }

    public string LoadScenarioDiskAsset(string scenarioCode, string fileName) =>
        LoadScenarioAsset(scenarioCode, fileName);

    public string ResolveTestSuiteSource(ScenarioDetailDto scenario)
    {
        var inline = GetProjectBriefString(scenario.ProjectBrief, "testSuiteSource");
        return !string.IsNullOrWhiteSpace(inline)
            ? inline
            : LoadScenarioAsset(scenario.Code, "Tests.cs");
    }

    public string ResolveSampleRunnerSource(ScenarioDetailDto scenario)
    {
        var inline = GetProjectBriefString(scenario.ProjectBrief, "sampleRunnerSource");
        return !string.IsNullOrWhiteSpace(inline)
            ? inline
            : LoadScenarioAsset(scenario.Code, "SampleRunner.cs");
    }

    public async Task<CodeRunResponse> RunScenarioCodeAsync(
        ScenarioDetailDto scenario,
        IReadOnlyList<CodeFileInput> submittedFiles,
        CancellationToken ct)
    {
        var mergedFiles = MergeWithReadOnlyStarterFiles(scenario, submittedFiles);
        var sampleRunner = ResolveSampleRunnerSource(scenario);

        var harnessFiles = new List<CodeFileInput>();
        if (!string.IsNullOrWhiteSpace(sampleRunner))
        {
            harnessFiles.Add(new CodeFileInput("__DevExHarness/SampleRunner.cs", sampleRunner));
            harnessFiles.Add(new CodeFileInput("__DevExHarness/Program.cs", SampleProgramSource));
        }

        return await _executionService.ExecuteAsync(
            cacheScope: $"run:{scenario.Code}",
            learnerFiles: mergedFiles,
            harnessFiles: harnessFiles,
            ct: ct);
    }

    public async Task<TestRunResponse> RunScenarioTestsAsync(
        ScenarioDetailDto scenario,
        IReadOnlyList<CodeFileInput> submittedFiles,
        CancellationToken ct)
    {
        var testSource = ResolveTestSuiteSource(scenario);
        if (string.IsNullOrWhiteSpace(testSource))
        {
            return new TestRunResponse(
                Success: false,
                Compiled: false,
                TimedOut: false,
                MemoryExceeded: false,
                PassedCount: 0,
                FailedCount: 0,
                TotalCount: 0,
                Tests: [],
                Diagnostics: [],
                Stdout: string.Empty,
                Stderr: $"No predefined test suite found for scenario '{scenario.Code}'.",
                CompileMs: 0,
                ExecutionMs: 0,
                Backend: _executionService.GetStatus().ActiveBackend,
                Cached: false);
        }

        var mergedFiles = MergeWithReadOnlyStarterFiles(scenario, submittedFiles);
        return await ExecuteTestSuiteAsync(
            cacheScope: $"test:{scenario.Code}",
            learnerFiles: mergedFiles,
            testSource: testSource,
            expectedTestCount: ParseTestMetadataFromSource(testSource).Count,
            ct: ct);
    }

    /// <summary>
    /// Dry-runs authored starter files + test suite (and optional sample harness) inside the isolated runner
    /// for Content Creators / Admins validating a scenario before publishing (Spec: FR-36, R-01).
    /// </summary>
    public async Task<(TestRunResponse? TestRun, CodeRunResponse? SampleRun)> ValidateDraftInRunnerAsync(
        string scenarioCode,
        IReadOnlyList<CodeFileInput> starterFiles,
        string? testSuiteSource,
        string? sampleRunnerSource,
        bool runSampleHarness,
        CancellationToken ct)
    {
        var safeCode = string.IsNullOrWhiteSpace(scenarioCode) ? "DRAFT" : scenarioCode.Trim().ToUpperInvariant();
        TestRunResponse? testRun = null;
        CodeRunResponse? sampleRun = null;

        if (!string.IsNullOrWhiteSpace(testSuiteSource))
        {
            testRun = await ExecuteTestSuiteAsync(
                cacheScope: $"validate-test:{safeCode}",
                learnerFiles: starterFiles,
                testSource: testSuiteSource,
                expectedTestCount: ParseTestMetadataFromSource(testSuiteSource).Count,
                ct: ct);
        }

        if (runSampleHarness && !string.IsNullOrWhiteSpace(sampleRunnerSource))
        {
            var harnessFiles = new List<CodeFileInput>
            {
                new("__DevExHarness/SampleRunner.cs", sampleRunnerSource),
                new("__DevExHarness/Program.cs", SampleProgramSource)
            };

            sampleRun = await _executionService.ExecuteAsync(
                cacheScope: $"validate-sample:{safeCode}",
                learnerFiles: starterFiles,
                harnessFiles: harnessFiles,
                ct: ct);
        }

        return (testRun, sampleRun);
    }

    private async Task<TestRunResponse> ExecuteTestSuiteAsync(
        string cacheScope,
        IReadOnlyList<CodeFileInput> learnerFiles,
        string testSource,
        int expectedTestCount,
        CancellationToken ct)
    {
        var harnessFiles = new List<CodeFileInput>
        {
            new("__DevExHarness/DevExTestHarness.cs", TestHarnessSource),
            new("__DevExHarness/ScenarioTests.cs", testSource)
        };

        var exec = await _executionService.ExecuteAsync(
            cacheScope: cacheScope,
            learnerFiles: learnerFiles,
            harnessFiles: harnessFiles,
            ct: ct);

        if (!exec.Compiled || exec.TimedOut || exec.MemoryExceeded)
        {
            return new TestRunResponse(
                Success: false,
                Compiled: exec.Compiled,
                TimedOut: exec.TimedOut,
                MemoryExceeded: exec.MemoryExceeded,
                PassedCount: 0,
                FailedCount: 0,
                TotalCount: expectedTestCount,
                Tests: [],
                Diagnostics: exec.Diagnostics,
                Stdout: exec.Stdout,
                Stderr: exec.Stderr,
                CompileMs: exec.CompileMs,
                ExecutionMs: exec.ExecutionMs,
                Backend: exec.Backend,
                Cached: exec.Cached);
        }

        var (tests, cleanStdout) = ExtractTestResults(exec.Stdout);
        var passed = tests.Count(t => t.Passed);
        var failed = tests.Count - passed;

        return new TestRunResponse(
            Success: tests.Count > 0 && failed == 0,
            Compiled: true,
            TimedOut: false,
            MemoryExceeded: false,
            PassedCount: passed,
            FailedCount: failed,
            TotalCount: tests.Count,
            Tests: tests,
            Diagnostics: exec.Diagnostics,
            Stdout: cleanStdout,
            Stderr: exec.Stderr,
            CompileMs: exec.CompileMs,
            ExecutionMs: exec.ExecutionMs,
            Backend: exec.Backend,
            Cached: exec.Cached);
    }

    private static string GetProjectBriefString(JsonElement projectBrief, string propertyName)
    {
        if (projectBrief.ValueKind == JsonValueKind.Object
            && projectBrief.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString() ?? string.Empty;
        }

        return string.Empty;
    }

    private IReadOnlyList<CodeFileInput> MergeWithReadOnlyStarterFiles(
        ScenarioDetailDto scenario,
        IReadOnlyList<CodeFileInput> submittedFiles)
    {
        var starterFiles = LoadStarterFiles(scenario);
        var readOnlyMap = starterFiles
            .Where(f => f.IsReadOnly)
            .ToDictionary(f => f.VirtualPath, f => f.Content, StringComparer.OrdinalIgnoreCase);

        var merged = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in submittedFiles)
        {
            if (string.IsNullOrWhiteSpace(file.Path))
            {
                continue;
            }

            var key = file.Path.Replace('\\', '/').Trim().TrimStart('/');
            if (readOnlyMap.ContainsKey(key))
            {
                // Enforce server-authoritative content for read-only model/contract files
                continue;
            }

            merged[key] = file.Content ?? string.Empty;
        }

        // Always include read-only starter files so submitted editable files compile against them
        foreach (var kv in readOnlyMap)
        {
            merged[kv.Key] = kv.Value;
        }

        return merged
            .Select(kv => new CodeFileInput(kv.Key, kv.Value))
            .ToList();
    }

    private (IReadOnlyList<TestCaseResultDto> Tests, string CleanStdout) ExtractTestResults(string rawStdout)
    {
        if (string.IsNullOrEmpty(rawStdout))
        {
            return ([], string.Empty);
        }

        var markerIdx = rawStdout.LastIndexOf(TestResultsPrefix, StringComparison.Ordinal);
        if (markerIdx < 0)
        {
            return ([], rawStdout.Trim());
        }

        var userStdout = rawStdout[..markerIdx].Trim();
        var jsonPart = rawStdout[(markerIdx + TestResultsPrefix.Length)..].Trim();
        var newlineIdx = jsonPart.IndexOf('\n');
        if (newlineIdx >= 0)
        {
            jsonPart = jsonPart[..newlineIdx].Trim();
        }

        try
        {
            var parsed = JsonSerializer.Deserialize<List<TestCaseResultDto>>(jsonPart, HarnessJsonOptions);
            return (parsed ?? [], userStdout);
        }
        catch (JsonException ex)
        {
            _logger.LogWarning(ex, "Failed to parse structured test harness JSON output.");
            return ([], rawStdout.Trim());
        }
    }

    private string LoadScenarioAsset(string scenarioCode, string fileName)
    {
        var safeCode = Regex.Replace(scenarioCode.Trim().ToUpperInvariant(), @"[^A-Z0-9\-]", string.Empty);
        if (string.IsNullOrEmpty(safeCode))
        {
            return string.Empty;
        }

        var fullPath = Path.Combine(_repoRoot, "db", "seed", "tests", safeCode, fileName);
        if (!File.Exists(fullPath))
        {
            return string.Empty;
        }

        return File.ReadAllText(fullPath);
    }

    private string LoadDiskFile(string diskSourcePath)
    {
        if (string.IsNullOrWhiteSpace(diskSourcePath))
        {
            return string.Empty;
        }

        var relative = diskSourcePath.Replace('\\', '/').Trim().TrimStart('/');
        if (relative.Contains("..", StringComparison.Ordinal))
        {
            return string.Empty;
        }

        var fullPath = Path.Combine(_repoRoot, relative.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(fullPath))
        {
            _logger.LogWarning("Starter file not found on disk: {Path}", fullPath);
            return $"// Starter file '{relative}' could not be loaded.\n";
        }

        return File.ReadAllText(fullPath);
    }

    private static string ResolveRepoRoot(string contentRootPath)
    {
        // In local dev, ContentRootPath is <repo>/devex and db/ lives in <repo>/db.
        // In container publish, db/ may be copied directly into ContentRootPath.
        if (Directory.Exists(Path.Combine(contentRootPath, "db")))
        {
            return contentRootPath;
        }

        var parent = Directory.GetParent(contentRootPath)?.FullName;
        if (!string.IsNullOrEmpty(parent) && Directory.Exists(Path.Combine(parent, "db")))
        {
            return parent;
        }

        return contentRootPath;
    }

    private static string GetJsonString(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.String
            ? v.GetString() ?? string.Empty
            : string.Empty;

    private static bool GetJsonBool(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && (v.ValueKind == JsonValueKind.True || v.ValueKind == JsonValueKind.False)
            && v.GetBoolean();

    private static int GetJsonInt(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var n)
            ? n
            : 0;

    [GeneratedRegex(@"new(?:\s+DevExTestCase)?\s*\(\s*""(?<id>T\d+)""\s*,\s*""(?<name>[^""]+)""\s*,\s*""(?<cat>[^""]+)""", RegexOptions.Multiline)]
    private static partial Regex TestCaseDeclarationRegex();
}
