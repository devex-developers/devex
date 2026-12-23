using devex.Models;

namespace devex.Services;

public interface IRunnerSpecValidator
{
    RunnerEnvironmentSpecDto GetEnvironmentSpec();

    ScenarioRunnerSpecDto DefaultRunnerSpec();

    (bool Aligned, IReadOnlyList<RunnerAlignmentIssueDto> Issues, IReadOnlyList<TestCaseMetadataDto> ParsedTests)
        ValidateAlignment(
            IReadOnlyList<ScenarioStarterFileAuthoringDto>? starterFiles,
            string? testSuiteSource,
            string? sampleRunnerSource,
            ScenarioRunnerSpecDto? runnerSpec);
}
