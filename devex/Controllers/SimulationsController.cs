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
    private readonly SimulationTaskService _taskService;
    private readonly IServiceScopeFactory _scopeFactory;

    public SimulationsController(
        IScenarioService scenarioService,
        ITestRunnerService testRunnerService,
        ICodeExecutionService executionService,
        TeamFeedService teamFeed,
        SimulationTaskService taskService,
        IServiceScopeFactory scopeFactory)
    {
        _scenarioService = scenarioService;
        _testRunnerService = testRunnerService;
        _executionService = executionService;
        _teamFeed = teamFeed;
        _taskService = taskService;
        _scopeFactory = scopeFactory;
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

        int unreadCount = 0;
        int submissionCount = 0;
        string? prStatus = null;
        TaskBoardProgressDto? taskProgress = null;

        if (!isPreviewMode && userId.HasValue)
        {
            var uid = userId.Value;
            var unreadTask = _teamFeed.GetChannelUnreadCountAsync(uid, scenario.Code, ct);
            var subCountTask = Task.Run(async () =>
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<TaskSubmissionService>()
                    .GetSubmissionCountAsync(uid, scenario.Id, ct);
            }, ct);
            var prTask = Task.Run(async () =>
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<PullRequestService>()
                    .GetPullRequestStatusAsync(uid, scenario.Id, ct);
            }, ct);
            var taskProgTask = Task.Run(async () =>
            {
                await using var scope = _scopeFactory.CreateAsyncScope();
                return await scope.ServiceProvider.GetRequiredService<SimulationTaskService>()
                    .GetProgressSummaryAsync(uid, scenario.Id, ct);
            }, ct);

            await Task.WhenAll(unreadTask, subCountTask, prTask, taskProgTask);

            unreadCount = unreadTask.Result;
            submissionCount = subCountTask.Result;
            prStatus = prTask.Result;
            taskProgress = taskProgTask.Result;
        }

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
        TaskBoardResponse? board = null;
        if (enrolledBoards.Count > 0)
        {
            var preferredCode = Request.Cookies[ScenarioContextService.CookieName];
            var selectedBoard = !string.IsNullOrWhiteSpace(preferredCode)
                ? enrolledBoards.FirstOrDefault(b =>
                    string.Equals(b.ScenarioCode, preferredCode.Trim(), StringComparison.OrdinalIgnoreCase))
                : null;
            var targetCode = (selectedBoard ?? enrolledBoards[0]).ScenarioCode;
            board = await _taskService.GetBoardAsync(userId, targetCode, ct);
        }

        var roleLabel = auth.Profile.Role switch
        {
            "content_creator" => "Content Creator",
            "admin" => "Admin",
            _ => "Learner"
        };

        var vm = new TaskBoardViewModel(board, auth.Profile.DisplayName, roleLabel, enrolledBoards);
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

        var boardTask = _taskService.GetBoardAsync(userId, code, ct);
        var enrolledBoardsTask = Task.Run(async () =>
        {
            await using var scope = _scopeFactory.CreateAsyncScope();
            return await scope.ServiceProvider.GetRequiredService<SimulationTaskService>()
                .ListEnrolledBoardOptionsAsync(userId, ct);
        }, ct);

        await Task.WhenAll(boardTask, enrolledBoardsTask);

        var board = boardTask.Result;
        if (board is null)
        {
            return Redirect("/simulations/board");
        }

        var enrolledBoards = enrolledBoardsTask.Result;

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
