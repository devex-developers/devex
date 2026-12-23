using devex.Models;
using devex.Services;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace devex.Tests;

[TestFixture]
public sealed class RunnerSpecValidatorTests
{
    private CodeExecutionService _executionService = null!;
    private RunnerSpecValidator _validator = null!;

    private const string ValidStarterCode = """
        namespace Demo;
        public sealed class Calculator
        {
            public int Add(int a, int b) => a + b;
        }
        """;

    private const string ValidTestSuite = """
        namespace DevEx.TestHarness;

        public static class ScenarioTests
        {
            public static IReadOnlyList<DevExTestCase> GetTests() =>
            [
                new("T1", "Adds positive numbers", "FR-01", () => { }),
                new DevExTestCase("T2", "Handles zero", "FR-02", () => { })
            ];
        }
        """;

    private const string ValidSampleRunner = """
        namespace DevEx.TestHarness;

        public static class ScenarioEntry
        {
            public static void Run()
            {
                Console.WriteLine("Ready");
            }
        }
        """;

    [SetUp]
    public void SetUp()
    {
        var options = Options.Create(new CodeExecutionOptions
        {
            Mode = "Local",
            ExecutionTimeoutSeconds = 5,
            MemoryLimitMb = 256,
            MaxFileCount = 4,
            MaxTotalCodeBytes = 4096
        });

        _executionService = new CodeExecutionService(options, NullLogger<CodeExecutionService>.Instance);
        _validator = new RunnerSpecValidator(options, _executionService);
    }

    [TearDown]
    public void TearDown()
    {
        _executionService.Dispose();
    }

    private static IReadOnlyList<ScenarioStarterFileAuthoringDto> ValidStarterFiles() =>
    [
        new("Services/Calculator.cs", ValidStarterCode, IsReadOnly: false, IsEntryPoint: true, SortOrder: 1)
    ];

    [Test]
    public void ValidateAlignment_WithValidScenario_ReturnsAlignedWithParsedTests()
    {
        var (aligned, issues, parsedTests) = _validator.ValidateAlignment(
            ValidStarterFiles(),
            ValidTestSuite,
            ValidSampleRunner,
            _validator.DefaultRunnerSpec());

        Assert.Multiple(() =>
        {
            Assert.That(aligned, Is.True);
            Assert.That(issues, Is.Empty);
            Assert.That(parsedTests, Has.Count.EqualTo(2));
            Assert.That(parsedTests[0].Id, Is.EqualTo("T1"));
            Assert.That(parsedTests[1].Id, Is.EqualTo("T2"));
        });
    }

    [Test]
    public void DefaultRunnerSpec_ClampsTimeoutAndMemoryToHardLimits()
    {
        var oversizedOptions = Options.Create(new CodeExecutionOptions
        {
            ExecutionTimeoutSeconds = 30,
            MemoryLimitMb = 1024,
            CpuLimit = "0.5"
        });
        using var exec = new CodeExecutionService(oversizedOptions, NullLogger<CodeExecutionService>.Instance);
        var validator = new RunnerSpecValidator(oversizedOptions, exec);

        var spec = validator.DefaultRunnerSpec();

        Assert.Multiple(() =>
        {
            Assert.That(spec.TargetFramework, Is.EqualTo(RunnerSpecValidator.SupportedTargetFramework));
            Assert.That(spec.TimeoutSeconds, Is.EqualTo(RunnerSpecValidator.HardMaxTimeoutSeconds));
            Assert.That(spec.MemoryLimitMb, Is.EqualTo(RunnerSpecValidator.HardMaxMemoryLimitMb));
            Assert.That(spec.NetworkDisabled, Is.True);
        });
    }

    [Test]
    public void ValidateAlignment_WithInvalidRunnerSpec_ReportsSpecErrors()
    {
        var badSpec = new ScenarioRunnerSpecDto(
            TargetFramework: "net8.0",
            TimeoutSeconds: 10,
            MemoryLimitMb: 512,
            CpuLimit: "1.0",
            NetworkDisabled: false);

        var (aligned, issues, _) = _validator.ValidateAlignment(
            ValidStarterFiles(),
            ValidTestSuite,
            ValidSampleRunner,
            badSpec);

        var codes = issues.Select(i => i.Code).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(aligned, Is.False);
            Assert.That(codes, Contains.Item("RUNNER_TFM"));
            Assert.That(codes, Contains.Item("RUNNER_TIMEOUT"));
            Assert.That(codes, Contains.Item("RUNNER_MEMORY"));
            Assert.That(codes, Contains.Item("RUNNER_NETWORK"));
        });
    }

    [Test]
    public void ValidateAlignment_WithUnsafeDuplicateNonCsAndMainFiles_ReportsFileErrors()
    {
        var badFiles = new List<ScenarioStarterFileAuthoringDto>
        {
            new("../Escape.cs", "class A {}", IsReadOnly: true, IsEntryPoint: false, SortOrder: 1),
            new("Notes.txt", "plain text", IsReadOnly: true, IsEntryPoint: false, SortOrder: 2),
            new("__DevExHarness/Injected.cs", "class B {}", IsReadOnly: true, IsEntryPoint: false, SortOrder: 3),
            new("Program.cs", "class P { static void Main() {} }", IsReadOnly: true, IsEntryPoint: false, SortOrder: 4),
            new("Program.cs", "class P2 {}", IsReadOnly: true, IsEntryPoint: false, SortOrder: 5)
        };

        var (aligned, issues, _) = _validator.ValidateAlignment(
            badFiles,
            ValidTestSuite,
            ValidSampleRunner,
            _validator.DefaultRunnerSpec());

        var codes = issues.Select(i => i.Code).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(aligned, Is.False);
            Assert.That(codes, Contains.Item("FILES_LIMIT"));
            Assert.That(codes, Contains.Item("FILE_PATH_UNSAFE"));
            Assert.That(codes, Contains.Item("FILE_EXT"));
            Assert.That(codes, Contains.Item("FILE_RESERVED"));
            Assert.That(codes, Contains.Item("FILE_MAIN_CONFLICT"));
            Assert.That(codes, Contains.Item("FILE_DUPLICATE"));
            Assert.That(codes, Contains.Item("FILES_NO_EDITABLE"));
            Assert.That(codes, Contains.Item("FILES_NO_ENTRY"));
        });
    }

    [Test]
    public void ValidateAlignment_WhenCombinedStarterBytesExceedCap_ReportsFileSizeError()
    {
        var oversizedFile = new ScenarioStarterFileAuthoringDto(
            "Services/Big.cs",
            new string('a', 5000),
            IsReadOnly: false,
            IsEntryPoint: true,
            SortOrder: 1);

        var (aligned, issues, _) = _validator.ValidateAlignment(
            [oversizedFile],
            ValidTestSuite,
            ValidSampleRunner,
            _validator.DefaultRunnerSpec());

        Assert.Multiple(() =>
        {
            Assert.That(aligned, Is.False);
            Assert.That(issues.Select(i => i.Code), Contains.Item("FILES_SIZE"));
        });
    }

    [Test]
    public void ValidateAlignment_WithBrokenTestSuiteContract_ReportsContractAndDuplicateIdErrors()
    {
        var duplicateTests = """
            namespace WrongNamespace;
            public static class OtherTests
            {
                public static void Setup()
                {
                    var a = new("T1", "First", "FR-01", () => { });
                    var b = new("T1", "Duplicate", "FR-01", () => { });
                }
            }
            """;

        var (aligned, issues, _) = _validator.ValidateAlignment(
            ValidStarterFiles(),
            duplicateTests,
            ValidSampleRunner,
            _validator.DefaultRunnerSpec());

        var codes = issues.Select(i => i.Code).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(aligned, Is.False);
            Assert.That(codes, Contains.Item("TESTS_NAMESPACE"));
            Assert.That(codes, Contains.Item("TESTS_CONTRACT"));
            Assert.That(codes, Contains.Item("TESTS_DUPLICATE_ID"));
        });
    }

    [Test]
    public void ValidateAlignment_WithMissingSampleRunnerAndSandboxHazards_WarnsWithoutBlockingAlignment()
    {
        var hazardousStarter = new ScenarioStarterFileAuthoringDto(
            "Services/Risky.cs",
            """
            using System.Diagnostics;
            using System.Net.Http;
            namespace Demo;
            public sealed class Risky
            {
                public void Run() { Process.Start("ls"); _ = new HttpClient(); Thread.Sleep(10); }
            }
            """,
            IsReadOnly: false,
            IsEntryPoint: true,
            SortOrder: 1);

        var (aligned, issues, _) = _validator.ValidateAlignment(
            [hazardousStarter],
            ValidTestSuite,
            sampleRunnerSource: null,
            _validator.DefaultRunnerSpec());

        var codes = issues.Select(i => i.Code).ToList();
        Assert.Multiple(() =>
        {
            Assert.That(aligned, Is.True);
            Assert.That(issues.All(i => i.Severity == "warning"), Is.True);
            Assert.That(codes, Contains.Item("SAMPLE_MISSING"));
            Assert.That(codes, Contains.Item("SANDBOX_PROCESS"));
            Assert.That(codes, Contains.Item("SANDBOX_NETWORK"));
            Assert.That(codes, Contains.Item("SANDBOX_SLEEP"));
        });
    }

    [Test]
    public void ValidateAlignment_WithInvalidSampleRunnerContract_ReportsError()
    {
        var (aligned, issues, _) = _validator.ValidateAlignment(
            ValidStarterFiles(),
            ValidTestSuite,
            sampleRunnerSource: "public static class WrongEntry {}",
            _validator.DefaultRunnerSpec());

        Assert.Multiple(() =>
        {
            Assert.That(aligned, Is.False);
            Assert.That(issues.Select(i => i.Code), Contains.Item("SAMPLE_CONTRACT"));
        });
    }

    [Test]
    public void ParseTestMetadataFromSource_ExtractsTargetTypedAndExplicitTestCases()
    {
        var parsed = TestRunnerService.ParseTestMetadataFromSource(ValidTestSuite);

        Assert.That(parsed, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(parsed[0], Is.EqualTo(new TestCaseMetadataDto("T1", "Adds positive numbers", "FR-01")));
            Assert.That(parsed[1], Is.EqualTo(new TestCaseMetadataDto("T2", "Handles zero", "FR-02")));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("public class NoTestsHere {}")]
    public void ParseTestMetadataFromSource_WithEmptyOrUnmatchedSource_ReturnsEmpty(string? source)
    {
        Assert.That(TestRunnerService.ParseTestMetadataFromSource(source), Is.Empty);
    }
}
