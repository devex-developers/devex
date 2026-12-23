using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// API endpoints for loading C# workspace starter files, executing code in an isolated sandbox,
/// and running predefined unit test suites (Spec: FR-12, FR-13, FR-14, FR-15, FR-16, FR-18).
/// </summary>
[ApiController]
[Route("api/workspace")]
[RequireAuth]
[AutoValidateAntiforgeryToken]
public sealed class CodeExecutionApiController : ControllerBase
{
    private readonly IScenarioService _scenarioService;
    private readonly ITestRunnerService _testRunnerService;
    private readonly ICodeExecutionService _executionService;
    private readonly TeamFeedService _teamFeed;

    public CodeExecutionApiController(
        IScenarioService scenarioService,
        ITestRunnerService testRunnerService,
        ICodeExecutionService executionService,
        TeamFeedService teamFeed)
    {
        _scenarioService = scenarioService;
        _testRunnerService = testRunnerService;
        _executionService = executionService;
        _teamFeed = teamFeed;
    }

    [HttpGet("status")]
    public IActionResult GetStatus()
    {
        return Ok(new { status = _executionService.GetStatus() });
    }

    [HttpGet("{idOrCode}")]
    public async Task<IActionResult> GetWorkspace(string idOrCode, CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth()!;
        var isLearner = string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal);
        Guid? userId = Guid.TryParse(auth.User.Id, out var parsed) ? parsed : null;

        var scenario = isLearner
            ? await _scenarioService.GetPublishedScenarioAsync(idOrCode, userId, ct)
            : await _scenarioService.GetScenarioForPreviewAsync(idOrCode, ct);
        if (scenario is null)
        {
            return NotFound(new { error = "Scenario not found." });
        }

        var files = _testRunnerService.LoadStarterFiles(scenario);
        var tests = _testRunnerService.GetScenarioTestMetadata(scenario);
        var status = _executionService.GetStatus();

        return Ok(new WorkspaceBootstrapResponse(scenario, files, tests, status));
    }

    [HttpPost("{idOrCode}/run")]
    public async Task<IActionResult> RunCode(
        string idOrCode,
        [FromBody] CodeRunRequest? request,
        CancellationToken ct)
    {
        if (request?.Files is null || request.Files.Count == 0)
        {
            return BadRequest(new { error = "At least one C# file is required." });
        }

        var auth = HttpContext.GetDevExAuth()!;
        var isLearner = string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal);
        Guid? userId = Guid.TryParse(auth.User.Id, out var parsed) ? parsed : null;

        var scenario = isLearner
            ? await _scenarioService.GetPublishedScenarioAsync(idOrCode, userId, ct)
            : await _scenarioService.GetScenarioForPreviewAsync(idOrCode, ct);
        if (scenario is null)
        {
            return NotFound(new { error = "Scenario not found." });
        }

        try
        {
            var result = await _testRunnerService.RunScenarioCodeAsync(scenario, request.Files, ct);
            if (isLearner && userId.HasValue)
            {
                var teamUpdate = await _teamFeed.TryTriggerCodeRunResultAsync(userId.Value, scenario, result, ct);
                if (teamUpdate is not null)
                {
                    result = result with { TeamUpdate = teamUpdate };
                }
            }

            return Ok(result);
        }
        catch (InvalidCodeSubmissionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (ExecutionQueueFullException ex)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = ex.Message });
        }
        catch (ExecutionBackendUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = ex.Message });
        }
    }

    [HttpPost("{idOrCode}/test")]
    public async Task<IActionResult> RunTests(
        string idOrCode,
        [FromBody] CodeRunRequest? request,
        CancellationToken ct)
    {
        if (request?.Files is null || request.Files.Count == 0)
        {
            return BadRequest(new { error = "At least one C# file is required." });
        }

        var auth = HttpContext.GetDevExAuth()!;
        var isLearner = string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal);
        Guid? userId = Guid.TryParse(auth.User.Id, out var parsed) ? parsed : null;

        var scenario = isLearner
            ? await _scenarioService.GetPublishedScenarioAsync(idOrCode, userId, ct)
            : await _scenarioService.GetScenarioForPreviewAsync(idOrCode, ct);
        if (scenario is null)
        {
            return NotFound(new { error = "Scenario not found." });
        }

        try
        {
            var result = await _testRunnerService.RunScenarioTestsAsync(scenario, request.Files, ct);
            if (isLearner && userId.HasValue)
            {
                var teamUpdate = await _teamFeed.TryTriggerTestRunResultAsync(userId.Value, scenario, result, ct);
                if (teamUpdate is not null)
                {
                    result = result with { TeamUpdate = teamUpdate };
                }
            }

            return Ok(result);
        }
        catch (InvalidCodeSubmissionException ex)
        {
            return BadRequest(new { error = ex.Message });
        }
        catch (ExecutionQueueFullException ex)
        {
            return StatusCode(StatusCodes.Status429TooManyRequests, new { error = ex.Message });
        }
        catch (ExecutionBackendUnavailableException ex)
        {
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new { error = ex.Message });
        }
    }
}
