using devex.Filters;
using devex.Models;
using devex.Services;
using Microsoft.AspNetCore.Mvc;

namespace devex.Controllers;

/// <summary>
/// /simulations scenario catalog page. ProtectedRoutesMiddleware redirects signed-out visitors.
/// </summary>
[Route("simulations")]
[RequirePageRole(UserRoles.Learner, UserRoles.Admin, UserRoles.ContentCreator)]
public sealed class SimulationsController : Controller
{
    private readonly IScenarioService _scenarioService;
    private readonly ITestRunnerService _testRunnerService;
    private readonly ICodeExecutionService _executionService;
    private readonly TeamFeedService _teamFeed;
    private readonly TaskSubmissionService _submissionService;
    private readonly PullRequestService _pullRequestService;
    private readonly SimulationTaskService _taskService;

    public SimulationsController(
        IScenarioService scenarioService,
        ITestRunnerService testRunnerService,
        ICodeExecutionService executionService,
        TeamFeedService teamFeed,
        TaskSubmissionService submissionService,
        PullRequestService pullRequestService,
        SimulationTaskService taskService)
    {
        _scenarioService = scenarioService;
        _testRunnerService = testRunnerService;
        _executionService = executionService;
        _teamFeed = teamFeed;
        _submissionService = submissionService;
        _pullRequestService = pullRequestService;
        _taskService = taskService;
    }

    [HttpGet("")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Index(
        [FromQuery(Name = "q")] string? query,
        [FromQuery] string? difficulty,
        [FromQuery] string[]? skill,
        [FromQuery] string? status,
        CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fsimulations");
        }

        var normalizedDifficulty = ScenarioService.TryParseDifficultyFilter(difficulty, out var parsedDifficulty)
            ? (parsedDifficulty?.ToString().ToLowerInvariant() ?? string.Empty)
            : string.Empty;

        var normalizedStatus = EnrollmentService.TryParseStatusFilter(status, out var parsedStatus)
            ? (parsedStatus?.ToString().ToLowerInvariant() ?? string.Empty)
            : string.Empty;

        var selectedSkills = ScenarioService.NormalizeSkillFilters(skill);
        Guid? userId = Guid.TryParse(auth.User.Id, out var parsedUserId) ? parsedUserId : null;
        var catalog = await _scenarioService.ListPublishedScenariosAsync(
            query,
            parsedDifficulty,
            selectedSkills,
            roleTrack: null,
            userId: userId,
            enrollmentStatus: parsedStatus,
            ct);

        var roleLabel = auth.Profile.Role switch
        {
            "content_creator" => "Content Creator",
            "admin" => "Admin",
            _ => "Learner"
        };

        var vm = new SimulationsCatalogViewModel(
            catalog,
            query?.Trim() ?? string.Empty,
            normalizedDifficulty,
            selectedSkills,
            normalizedStatus,
            auth.Profile.DisplayName,
            roleLabel,
            string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal));

        return View(vm);
    }

    [HttpGet("{code}/workspace")]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Workspace(string code, CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            var returnUrl = Uri.EscapeDataString($"/simulations/{code}/workspace");
            return Redirect($"/auth/sign-in?returnUrl={returnUrl}");
        }

        var isLearner = string.Equals(auth.Profile.Role, UserRoles.Learner, StringComparison.Ordinal);
        var isPreviewMode = !isLearner;

        Guid? userId = Guid.TryParse(auth.User.Id, out var parsedUserId) ? parsedUserId : null;
        var scenario = isPreviewMode
            ? await _scenarioService.GetScenarioForPreviewAsync(code, ct)
            : await _scenarioService.GetPublishedScenarioAsync(code, userId, ct);
        if (scenario is null)
        {
            return NotFound();
        }

        var files = _testRunnerService.LoadStarterFiles(scenario);
        var tests = _testRunnerService.GetScenarioTestMetadata(scenario);
        var status = _executionService.GetStatus();
        var unreadCount = !isPreviewMode && userId.HasValue
            ? await _teamFeed.GetChannelUnreadCountAsync(userId.Value, scenario.Code, ct)
            : 0;
        var submissionCount = !isPreviewMode && userId.HasValue
            ? await _submissionService.GetSubmissionCountAsync(userId.Value, scenario.Id, ct)
            : 0;
        var prStatus = !isPreviewMode && userId.HasValue
            ? await _pullRequestService.GetPullRequestStatusAsync(userId.Value, scenario.Id, ct)
            : null;
        var taskProgress = !isPreviewMode && userId.HasValue
            ? await _taskService.GetProgressSummaryAsync(userId.Value, scenario.Id, ct)
            : null;

        var vm = new WorkspaceViewModel(
            scenario,
            files,
            tests,
            status,
            auth.Profile.DisplayName,
            auth.User.Id,
            unreadCount,
            submissionCount,
            prStatus,
            IsPreviewMode: isPreviewMode,
            TaskProgress: taskProgress);

        return View(vm);
    }

    [HttpGet("board")]
    [RequirePageRole(UserRoles.Learner)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> BoardIndex(CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            return Redirect("/auth/sign-in?returnUrl=%2Fsimulations%2Fboard");
        }

        if (!Guid.TryParse(auth.User.Id, out var userId))
        {
            return Redirect("/simulations");
        }

        var enrolledBoards = await _taskService.ListEnrolledBoardOptionsAsync(userId, ct);
        if (enrolledBoards.Count > 0)
        {
            return Redirect($"/simulations/{Uri.EscapeDataString(enrolledBoards[0].ScenarioCode)}/board");
        }

        var vm = new TaskBoardViewModel(null, auth.Profile.DisplayName, "Learner", enrolledBoards);
        return View("Board", vm);
    }

    [HttpGet("{code}/board")]
    [RequirePageRole(UserRoles.Learner)]
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Board(string code, CancellationToken ct)
    {
        var auth = HttpContext.GetDevExAuth();
        if (auth is null)
        {
            var returnUrl = Uri.EscapeDataString($"/simulations/{code}/board");
            return Redirect($"/auth/sign-in?returnUrl={returnUrl}");
        }

        if (!Guid.TryParse(auth.User.Id, out var userId))
        {
            return Redirect("/simulations");
        }

        var board = await _taskService.GetBoardAsync(userId, code, ct);
        if (board is null)
        {
            return Redirect("/simulations/board");
        }

        var enrolledBoards = await _taskService.ListEnrolledBoardOptionsAsync(userId, ct);

        var roleLabel = auth.Profile.Role switch
        {
            "content_creator" => "Content Creator",
            "admin" => "Admin",
            _ => "Learner"
        };

        var vm = new TaskBoardViewModel(board, auth.Profile.DisplayName, roleLabel, enrolledBoards);
        return View(vm);
    }
}
