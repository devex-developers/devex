using devex.Models;

namespace devex.Services;

public interface ITestRunnerService
{
    IReadOnlyList<WorkspaceFileDto> LoadStarterFiles(ScenarioDetailDto scenario);

    IReadOnlyList<TestCaseMetadataDto> GetScenarioTestMetadata(string scenarioCode);

    IReadOnlyList<TestCaseMetadataDto> GetScenarioTestMetadata(ScenarioDetailDto scenario);

    string LoadScenarioDiskAsset(string scenarioCode, string fileName);

    string ResolveTestSuiteSource(ScenarioDetailDto scenario);

    string ResolveSampleRunnerSource(ScenarioDetailDto scenario);

    Task<CodeRunResponse> RunScenarioCodeAsync(
        ScenarioDetailDto scenario,
        IReadOnlyList<CodeFileInput> submittedFiles,
        CancellationToken ct);

    Task<TestRunResponse> RunScenarioTestsAsync(
        ScenarioDetailDto scenario,
        IReadOnlyList<CodeFileInput> submittedFiles,
        CancellationToken ct);

    Task<(TestRunResponse? TestRun, CodeRunResponse? SampleRun)> ValidateDraftInRunnerAsync(
        string scenarioCode,
        IReadOnlyList<CodeFileInput> starterFiles,
        string? testSuiteSource,
        string? sampleRunnerSource,
        bool runSampleHarness,
        CancellationToken ct);
}
