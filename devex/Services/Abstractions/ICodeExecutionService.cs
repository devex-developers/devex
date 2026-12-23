using devex.Models;

namespace devex.Services;

public interface ICodeExecutionService
{
    ExecutionStatusDto GetStatus();

    Task<CodeRunResponse> ExecuteAsync(
        string cacheScope,
        IReadOnlyList<CodeFileInput> learnerFiles,
        IReadOnlyList<CodeFileInput> harnessFiles,
        CancellationToken ct);
}
