using System.Text.Json;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using devex.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;

namespace devex.Tests;

[TestFixture]
public sealed class SimulationTaskLifecycleTests
{
    private AppDbContext _db = null!;
    private Guid _userId;
    private ScenarioEntity _scenario = null!;
    private SimulationEnrollmentEntity _enrollment = null!;
    private SimulationTaskService _taskService = null!;
    private TeamFeedService _teamFeed = null!;
    private WorkspaceDraftService _draftService = null!;
    private TaskSubmissionService _submissionService = null!;
    private PullRequestService _prService = null!;
    private FakeTestRunnerService _testRunner = null!;

    [SetUp]
    public void SetUp()
    {
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseInMemoryDatabase($"devex-tasks-{Guid.NewGuid():N}")
            .Options;

        _db = new AppDbContext(options);
        _userId = Guid.NewGuid();

        _scenario = new ScenarioEntity
        {
            Id = Guid.NewGuid(),
            Code = "SCEN-CS-001",
            Title = "Daily Payroll & Overtime Engine",
            RoleTrack = "Backend C# Developer",
            DifficultyLevel = DifficultyLevel.Beginner,
            SourceType = ScenarioSource.BuiltIn,
            XpReward = 100,
            EstimatedMinutes = 45,
            RequiredSkills = ["C#"],
            CompanyContext = """{"name":"DevEx BPO","location":"Pasig","industry":"BPO","summary":"Payroll"}""",
            TeamContext = """{"squadName":"Core HR","leadRole":"Senior .NET Engineer","ticketId":"TALA-104","sprintGoal":"Ship payroll."}""",
            ProjectBrief = """
                {
                  "overview": "Build daily payroll.",
                  "functionalRequirements": [
                    { "id": "FR-01", "title": "Regular & Overtime", "description": "Calc base and OT", "acceptanceCriteria": ["<= 8h at 100%"] },
                    { "id": "FR-02", "title": "Holiday & Night Diff", "description": "Calc holiday", "acceptanceCriteria": ["200% holiday"] },
                    { "id": "FR-03", "title": "Validation & Rounding", "description": "Validate inputs", "acceptanceCriteria": ["AwayFromZero"] }
                  ]
                }
                """,
            StarterFiles = "[]",
            IsPublished = true,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };

        _enrollment = new SimulationEnrollmentEntity
        {
            Id = Guid.NewGuid(),
            UserId = _userId,
            ScenarioId = _scenario.Id,
            Status = EnrollmentStatus.Active,
            StartedAt = DateTimeOffset.UtcNow.AddMinutes(-30),
            CreatedAt = DateTimeOffset.UtcNow.AddMinutes(-30),
            UpdatedAt = DateTimeOffset.UtcNow.AddMinutes(-30)
        };

        _db.Scenarios.Add(_scenario);
        _db.SimulationEnrollments.Add(_enrollment);
        _db.SaveChanges();

        var scenarioService = new FakeScenarioService(_scenario);
        _testRunner = new FakeTestRunnerService();
        var execOptions = Options.Create(new CodeExecutionOptions());

        _taskService = new SimulationTaskService(_db);
        _teamFeed = new TeamFeedService(_db, NullLogger<TeamFeedService>.Instance);
        _draftService = new WorkspaceDraftService(_db, scenarioService, _testRunner, execOptions, _teamFeed, _taskService);
        _submissionService = new TaskSubmissionService(_db, scenarioService, _testRunner, _draftService, _teamFeed, _taskService, execOptions, NullLogger<TaskSubmissionService>.Instance);
        _prService = new PullRequestService(_db, scenarioService, _testRunner, _submissionService, _teamFeed, _taskService);
    }

    [TearDown]
    public void TearDown()
    {
        _db.Dispose();
    }

    [Test]
    public void ValidateTask_RejectsInvalidStateCombinations()
    {
        var validTask = new SimulationTaskEntity
        {
            Status = SimulationTaskStatus.InProgress,
            SubStatus = SimulationTaskSubStatus.Blocked,
            OwnerKind = SimulationTaskOwnerKind.Learner,
            IsLearnerEligible = true
        };
        Assert.DoesNotThrow(() => SimulationTaskService.ValidateTask(validTask));

        Assert.Throws<TaskBoardValidationException>(() => SimulationTaskService.ValidateTask(new SimulationTaskEntity
        {
            Status = "bogus",
            OwnerKind = SimulationTaskOwnerKind.Learner,
            IsLearnerEligible = true
        }));

        Assert.Throws<TaskBoardValidationException>(() => SimulationTaskService.ValidateTask(new SimulationTaskEntity
        {
            Status = SimulationTaskStatus.Todo,
            SubStatus = SimulationTaskSubStatus.Blocked,
            OwnerKind = SimulationTaskOwnerKind.Learner,
            IsLearnerEligible = true
        }));

        Assert.Throws<TaskBoardValidationException>(() => SimulationTaskService.ValidateTask(new SimulationTaskEntity
        {
            Status = SimulationTaskStatus.Todo,
            OwnerKind = SimulationTaskOwnerKind.Teammate,
            IsLearnerEligible = true
        }));

        Assert.Throws<TaskBoardValidationException>(() => SimulationTaskService.ValidateHistory(new TaskStatusHistoryEntity
        {
            FromStatus = SimulationTaskStatus.Todo,
            ToStatus = SimulationTaskStatus.InProgress,
            ChangeSource = "invalid_source"
        }));
    }

    [Test]
    public async Task UpdateStatus_BlocksInvalidTransitionsWithReasonCode()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var task = await _db.SimulationTasks.OrderBy(t => t.SortOrder).FirstAsync();

        var toReview = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(_userId, _scenario.Code, task.Id, SimulationTaskStatus.InReview, null));
        Assert.That(toReview!.ReasonCode, Is.EqualTo("must_start_work_first"));

        var toDone = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(_userId, _scenario.Code, task.Id, SimulationTaskStatus.Done, null));
        Assert.That(toDone!.ReasonCode, Is.EqualTo("done_requires_merged_pr"));

        var teammateTask = new SimulationTaskEntity
        {
            Id = Guid.NewGuid(),
            EnrollmentId = _enrollment.Id,
            UserId = _userId,
            ScenarioId = _scenario.Id,
            RequirementId = "TEAM-01",
            TaskKey = "TALA-104-T1",
            Title = "Contract Setup",
            Description = "Teammate task",
            Status = SimulationTaskStatus.InProgress,
            OwnerKind = SimulationTaskOwnerKind.Teammate,
            IsLearnerEligible = false,
            AssigneeName = "Izeah Arquillano",
            DueAt = DateTimeOffset.UtcNow.AddHours(1),
            AssignedAt = DateTimeOffset.UtcNow,
            StatusChangedAt = DateTimeOffset.UtcNow,
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        };
        _db.SimulationTasks.Add(teammateTask);
        await _db.SaveChangesAsync();

        var moveMate = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(_userId, _scenario.Code, teammateTask.Id, SimulationTaskStatus.Todo, null));
        Assert.That(moveMate!.ReasonCode, Is.EqualTo("teammate_owned"));

        var board = await _taskService.GetBoardAsync(_userId, _scenario.Code);
        Assert.That(board!.Progress.TotalTasks, Is.EqualTo(3));
        Assert.That(board.SquadProgress!.TotalTasks, Is.EqualTo(6));
    }

    [Test]
    public async Task UpdateStatus_DraggingUnassignedTaskToInProgress_ClaimsTask()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var fr2 = await _db.SimulationTasks.OrderBy(t => t.SortOrder).Skip(1).FirstAsync();
        fr2.OwnerKind = SimulationTaskOwnerKind.Unassigned;
        await _db.SaveChangesAsync();

        var moved = await _taskService.UpdateStatusAsync(_userId, _scenario.Code, fr2.Id, SimulationTaskStatus.InProgress, null);

        Assert.Multiple(() =>
        {
            Assert.That(moved.Task.Status, Is.EqualTo(SimulationTaskStatus.InProgress));
            Assert.That(moved.Task.OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Learner));
            Assert.That(moved.Task.History.First().ChangeSource, Is.EqualTo(TaskChangeSource.Claim));
        });
    }

    [Test]
    public async Task UpdateStatus_MovingToInReview_RequiresDraftOrSubmission()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var fr1 = await _db.SimulationTasks.OrderBy(t => t.SortOrder).FirstAsync();
        await _taskService.UpdateStatusAsync(_userId, _scenario.Code, fr1.Id, SimulationTaskStatus.InProgress, null);

        var ex = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(_userId, _scenario.Code, fr1.Id, SimulationTaskStatus.InReview, null));
        Assert.That(ex!.ReasonCode, Is.EqualTo("no_workspace_work"));

        var blocked = await _taskService.UpdateStatusAsync(
            _userId, _scenario.Code, fr1.Id, SimulationTaskStatus.InProgress, "Waiting on spec", subStatus: SimulationTaskSubStatus.Blocked);
        Assert.That(blocked.Task.SubStatus, Is.EqualTo(SimulationTaskSubStatus.Blocked));

        _db.WorkspaceCodeDrafts.Add(new WorkspaceCodeDraftEntity
        {
            Id = Guid.NewGuid(),
            UserId = _userId,
            ScenarioId = _scenario.Id,
            FilePath = "Services/PayrollCalculator.cs",
            CodeContent = "// draft",
            Language = "csharp",
            CreatedAt = DateTimeOffset.UtcNow,
            UpdatedAt = DateTimeOffset.UtcNow
        });
        await _db.SaveChangesAsync();

        var reviewed = await _taskService.UpdateStatusAsync(_userId, _scenario.Code, fr1.Id, SimulationTaskStatus.InReview, null);
        Assert.Multiple(() =>
        {
            Assert.That(reviewed.Task.Status, Is.EqualTo(SimulationTaskStatus.InReview));
            Assert.That(reviewed.Task.SubStatus, Is.Null);
        });

        var backToTodo = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(_userId, _scenario.Code, fr1.Id, SimulationTaskStatus.Todo, null));
        Assert.That(backToTodo!.ReasonCode, Is.EqualTo("invalid_transition"));
    }

    [Test]
    public async Task PausedEnrollment_ResumesOnTaskMoveOrDraftSave()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var tasks = await _db.SimulationTasks.OrderBy(t => t.SortOrder).ToListAsync();

        _enrollment.Status = EnrollmentStatus.Paused;
        _enrollment.PausedAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        await _db.SaveChangesAsync();

        var moveResult = await _taskService.UpdateStatusAsync(_userId, _scenario.Code, tasks[0].Id, SimulationTaskStatus.InProgress, null);
        Assert.Multiple(() =>
        {
            Assert.That(moveResult.AutoResumed, Is.True);
            Assert.That(_enrollment.Status, Is.EqualTo(EnrollmentStatus.Active));
            Assert.That(_enrollment.PausedAt, Is.Null);
            Assert.That(_enrollment.ResumedAt, Is.Not.Null);
        });

        _enrollment.Status = EnrollmentStatus.Paused;
        _enrollment.PausedAt = DateTimeOffset.UtcNow.AddMinutes(-2);
        _enrollment.PauseCount = 1;
        tasks[1].OwnerKind = SimulationTaskOwnerKind.Unassigned;
        await _db.SaveChangesAsync();

        var draftRes = await _draftService.SaveDraftAsync(
            _userId,
            _scenario.Code,
            new SaveWorkspaceDraftRequest([new WorkspaceDraftFileInput("Services/PayrollCalculator.cs", "// updated")], "csharp", tasks[1].Id));

        Assert.Multiple(() =>
        {
            Assert.That(draftRes.AutoResumed, Is.True);
            Assert.That(draftRes.TaskUpdate!.Id, Is.EqualTo(tasks[1].Id));
            Assert.That(draftRes.TaskUpdate.Status, Is.EqualTo(SimulationTaskStatus.InProgress));
            Assert.That(draftRes.TaskUpdate.OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Learner));
            Assert.That(draftRes.TeamUpdate, Is.Not.Null);
        });
    }

    [Test]
    public async Task SaveDraft_MovesActiveTaskToInProgress()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var tasks = await _db.SimulationTasks.OrderBy(t => t.SortOrder).ToListAsync();

        await _draftService.SaveDraftAsync(
            _userId,
            _scenario.Code,
            new SaveWorkspaceDraftRequest([new WorkspaceDraftFileInput("Services/PayrollCalculator.cs", "// v1")], "csharp", tasks[0].Id));

        var updated = await _db.SimulationTasks.OrderBy(t => t.SortOrder).ToListAsync();
        Assert.Multiple(() =>
        {
            Assert.That(updated[0].Status, Is.EqualTo(SimulationTaskStatus.InProgress));
            Assert.That(updated[1].Status, Is.EqualTo(SimulationTaskStatus.Todo));
            Assert.That(updated[2].Status, Is.EqualTo(SimulationTaskStatus.Todo));
        });
    }

    [Test]
    public async Task PullRequestFlow_SweepsTodoTasks_FlagsChangesRequested_AndCompletesOnMerge()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var tasks = await _db.SimulationTasks.OrderBy(t => t.SortOrder).ToListAsync();
        tasks[1].OwnerKind = SimulationTaskOwnerKind.Unassigned;
        tasks[2].OwnerKind = SimulationTaskOwnerKind.Unassigned;
        await _db.SaveChangesAsync();

        await _draftService.SaveDraftAsync(
            _userId,
            _scenario.Code,
            new SaveWorkspaceDraftRequest([new WorkspaceDraftFileInput("Services/PayrollCalculator.cs", "// v1")], "csharp", tasks[0].Id));

        _testRunner.NextResult = CreateTestResult(1, 3);
        var firstPr = await _prService.OpenOrPushAsync(
            _userId,
            "Alex Dev",
            _scenario.Code,
            new OpenOrUpdatePullRequestRequest(null, "First try", null, [new CodeFileInput("Services/PayrollCalculator.cs", "// v2-fail")]));

        var afterFail = await _db.SimulationTasks.Where(t => t.IsLearnerEligible).OrderBy(t => t.SortOrder).ToListAsync();
        Assert.Multiple(() =>
        {
            Assert.That(firstPr.PullRequest.Status, Is.EqualTo(PullRequestConstants.Statuses.ChangesRequested));
            Assert.That(afterFail.All(t => t.OwnerKind == SimulationTaskOwnerKind.Learner), Is.True);
            Assert.That(afterFail.All(t => t.Status == SimulationTaskStatus.InProgress), Is.True);
            Assert.That(afterFail.All(t => t.SubStatus == SimulationTaskSubStatus.ChangesRequested), Is.True);
        });

        var clearEx = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(_userId, _scenario.Code, afterFail[0].Id, SimulationTaskStatus.InProgress, null, clearSubStatus: true));
        Assert.That(clearEx!.ReasonCode, Is.EqualTo("changes_requested_requires_resubmission"));

        _testRunner.NextResult = CreateTestResult(3, 3);
        var secondPr = await _prService.OpenOrPushAsync(
            _userId,
            "Alex Dev",
            _scenario.Code,
            new OpenOrUpdatePullRequestRequest(null, "Fixed", null, [new CodeFileInput("Services/PayrollCalculator.cs", "public decimal Calc() => 1m;")]));

        var afterPass = await _db.SimulationTasks.Where(t => t.IsLearnerEligible).OrderBy(t => t.SortOrder).ToListAsync();
        Assert.Multiple(() =>
        {
            Assert.That(secondPr.PullRequest.Status, Is.EqualTo(PullRequestConstants.Statuses.Approved));
            Assert.That(afterPass.All(t => t.Status == SimulationTaskStatus.InReview), Is.True);
            Assert.That(afterPass.All(t => t.SubStatus is null), Is.True);
        });

        await _prService.MergeAsync(_userId, _scenario.Code);
        var afterMerge = await _db.SimulationTasks.OrderBy(t => t.SortOrder).ToListAsync();
        Assert.That(afterMerge.All(t => t.Status == SimulationTaskStatus.Done), Is.True);
    }

    [Test]
    public async Task CompletedEnrollment_BlocksTaskDraftSubmissionAndPrChanges()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        _enrollment.Status = EnrollmentStatus.Completed;
        _enrollment.CompletedAt = DateTimeOffset.UtcNow;
        await _db.SaveChangesAsync();

        var task = await _db.SimulationTasks.FirstAsync();

        Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(_userId, _scenario.Code, task.Id, SimulationTaskStatus.InProgress, null));
        Assert.ThrowsAsync<DraftConflictException>(async () =>
            await _draftService.SaveDraftAsync(_userId, _scenario.Code, new SaveWorkspaceDraftRequest([new WorkspaceDraftFileInput("Services/PayrollCalculator.cs", "// blocked")], "csharp")));
        Assert.ThrowsAsync<SubmissionConflictException>(async () =>
            await _submissionService.SubmitAsync(_userId, _scenario.Code, new SubmitTaskRequest([new CodeFileInput("Services/PayrollCalculator.cs", "// blocked")])));
        Assert.ThrowsAsync<PullRequestConflictException>(async () =>
            await _prService.OpenOrPushAsync(_userId, "Alex Dev", _scenario.Code, new OpenOrUpdatePullRequestRequest(null, null, null, [new CodeFileInput("Services/PayrollCalculator.cs", "// blocked")])));
    }

    [Test]
    public async Task GetTaskTimeline_ReturnsMergedActivityNewestFirst()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var fr1 = await _db.SimulationTasks.OrderBy(t => t.SortOrder).FirstAsync();

        _testRunner.NextResult = CreateTestResult(3, 3);
        await _prService.OpenOrPushAsync(
            _userId,
            "Alex Dev",
            _scenario.Code,
            new OpenOrUpdatePullRequestRequest(null, "Ready", null, [new CodeFileInput("Services/PayrollCalculator.cs", "public decimal Calc() => 1m;")]));

        _db.TeamFeedMessages.Add(new TeamFeedMessageEntity
        {
            Id = Guid.NewGuid(),
            UserId = _userId,
            ScenarioId = _scenario.Id,
            EnrollmentId = _enrollment.Id,
            MessageKind = TeamFeedConstants.MessageKinds.TeamUpdate,
            PersonaRole = TeamFeedConstants.PersonaRoles.TechLead,
            AuthorName = "Izeah Arquillano",
            AuthorTitle = "Senior .NET Engineer",
            Body = $"Nice work wrapping up {fr1.TaskKey}!",
            MetadataJson = "{}",
            IsRead = false,
            CreatedAt = DateTimeOffset.UtcNow.AddSeconds(5),
            UpdatedAt = DateTimeOffset.UtcNow.AddSeconds(5)
        });
        await _db.SaveChangesAsync();

        var timeline = await _taskService.GetTaskTimelineAsync(_userId, _scenario.Code, fr1.Id);

        Assert.That(timeline, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(timeline!.Any(x => x.Kind == "status_change"), Is.True);
            Assert.That(timeline.Any(x => x.Kind == "submission"), Is.True);
            Assert.That(timeline.Any(x => x.Kind == "pr_review"), Is.True);
            Assert.That(timeline.Any(x => x.Kind == "team_message"), Is.True);
            Assert.That(timeline, Is.Ordered.Descending.By(nameof(TaskActivityTimelineItemDto.OccurredAt)));
        });
    }

    [Test]
    public async Task EnsureTasksAssigned_SeedsOwnershipAndCompanionTeammateTickets()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var tasks = await _db.SimulationTasks.OrderBy(t => t.SortOrder).ToListAsync();

        Assert.That(tasks.Count, Is.EqualTo(5));
        Assert.That(tasks[0].OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Learner));
        Assert.That(tasks[1].OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Unassigned));
        Assert.That(tasks[2].OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Unassigned));
        Assert.That(tasks[3].OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Teammate));
        Assert.That(tasks[3].IsLearnerEligible, Is.False);
        Assert.That(tasks[4].OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Teammate));
        Assert.That(tasks[4].IsLearnerEligible, Is.False);

        var board = await _taskService.GetBoardAsync(_userId, _scenario.Code);
        Assert.That(board!.Progress.TotalTasks, Is.EqualTo(3));
        Assert.That(board.SquadProgress!.TotalTasks, Is.EqualTo(5));
    }

    [Test]
    public async Task ClaimAndUnassign_EnforcesTodoRuleForUnassign()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var fr2 = await _db.SimulationTasks.SingleAsync(t => t.RequirementId == "FR-02");

        var claimed = await _taskService.ClaimTaskAsync(_userId, _scenario.Code, fr2.Id);
        Assert.That(claimed.Task.OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Learner));

        var unassigned = await _taskService.UnassignTaskAsync(_userId, _scenario.Code, fr2.Id);
        Assert.That(unassigned.Task.OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Unassigned));

        await _taskService.UpdateStatusAsync(_userId, _scenario.Code, fr2.Id, SimulationTaskStatus.InProgress, null);
        var ex = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UnassignTaskAsync(_userId, _scenario.Code, fr2.Id));
        Assert.That(ex!.ReasonCode, Is.EqualTo("unassign_requires_todo"));
    }

    [Test]
    public async Task AdvanceTeammateTickets_ProgressesDeterministicallyByStage()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);

        await SimulationTaskService.AdvanceTeammateTicketsForStageAsync(_db, _enrollment.Id, "first_draft_saved");
        var lead = await _db.SimulationTasks.SingleAsync(t => t.RequirementId == "TEAM-01");
        Assert.That(lead.Status, Is.EqualTo(SimulationTaskStatus.InProgress));

        await SimulationTaskService.AdvanceTeammateTicketsForStageAsync(_db, _enrollment.Id, "all_tests_passed");
        var qa = await _db.SimulationTasks.SingleAsync(t => t.RequirementId == "TEAM-02");
        Assert.That(lead.Status, Is.EqualTo(SimulationTaskStatus.InReview));
        Assert.That(qa.Status, Is.EqualTo(SimulationTaskStatus.InProgress));

        await SimulationTaskService.AdvanceTeammateTicketsForStageAsync(_db, _enrollment.Id, "pr_merged");
        Assert.That(lead.Status, Is.EqualTo(SimulationTaskStatus.Done));
        Assert.That(qa.Status, Is.EqualTo(SimulationTaskStatus.Done));

        var leadHistory = await _db.TaskStatusHistory
            .Where(h => h.TaskId == lead.Id)
            .ToListAsync();
        Assert.That(leadHistory.All(h => h.ActorRole == TeamFeedConstants.PersonaRoles.TechLead), Is.True);
    }

    [Test]
    public async Task ClaimAndUnassign_RejectDroppedEnrollment_AndAutoResumePausedEnrollment()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var fr2 = await _db.SimulationTasks.SingleAsync(t => t.RequirementId == "FR-02");

        _enrollment.Status = EnrollmentStatus.Dropped;
        await _db.SaveChangesAsync();

        var claimDropped = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.ClaimTaskAsync(_userId, _scenario.Code, fr2.Id));
        Assert.That(claimDropped!.ReasonCode, Is.EqualTo("enrollment_dropped"));

        var unassignDropped = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UnassignTaskAsync(_userId, _scenario.Code, fr2.Id));
        Assert.That(unassignDropped!.ReasonCode, Is.EqualTo("enrollment_dropped"));

        _enrollment.Status = EnrollmentStatus.Paused;
        _enrollment.PausedAt = DateTimeOffset.UtcNow.AddMinutes(-5);
        await _db.SaveChangesAsync();

        var claimResumed = await _taskService.ClaimTaskAsync(_userId, _scenario.Code, fr2.Id);
        Assert.Multiple(() =>
        {
            Assert.That(claimResumed.AutoResumed, Is.True);
            Assert.That(_enrollment.Status, Is.EqualTo(EnrollmentStatus.Active));
            Assert.That(claimResumed.Task.OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Learner));
        });

        _enrollment.Status = EnrollmentStatus.Paused;
        _enrollment.PausedAt = DateTimeOffset.UtcNow.AddMinutes(-2);
        await _db.SaveChangesAsync();

        var unassignResumed = await _taskService.UnassignTaskAsync(_userId, _scenario.Code, fr2.Id);
        Assert.Multiple(() =>
        {
            Assert.That(unassignResumed.AutoResumed, Is.True);
            Assert.That(_enrollment.Status, Is.EqualTo(EnrollmentStatus.Active));
            Assert.That(unassignResumed.Task.OwnerKind, Is.EqualTo(SimulationTaskOwnerKind.Unassigned));
        });
    }

    [Test]
    public async Task UpdateStatus_PreventsChangesRequestedBypassAndManualSetting()
    {
        await _taskService.EnsureTasksAssignedAsync(_userId, _enrollment, _scenario);
        var fr1 = await _db.SimulationTasks.SingleAsync(t => t.RequirementId == "FR-01");

        var manualSetEx = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(
                _userId,
                _scenario.Code,
                fr1.Id,
                SimulationTaskStatus.InProgress,
                null,
                subStatus: SimulationTaskSubStatus.ChangesRequested));
        Assert.That(manualSetEx!.ReasonCode, Is.EqualTo("changes_requested_pr_only"));

        await _draftService.SaveDraftAsync(
            _userId,
            _scenario.Code,
            new SaveWorkspaceDraftRequest([new WorkspaceDraftFileInput("Services/PayrollCalculator.cs", "// v1")], "csharp", fr1.Id));

        _testRunner.NextResult = CreateTestResult(1, 3);
        await _prService.OpenOrPushAsync(
            _userId,
            "Alex Dev",
            _scenario.Code,
            new OpenOrUpdatePullRequestRequest(null, "First try", null, [new CodeFileInput("Services/PayrollCalculator.cs", "// fail")]));

        var toTodoEx = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(_userId, _scenario.Code, fr1.Id, SimulationTaskStatus.Todo, null));
        Assert.That(toTodoEx!.ReasonCode, Is.EqualTo("changes_requested_requires_resubmission"));

        var toReviewEx = Assert.ThrowsAsync<TaskBoardConflictException>(async () =>
            await _taskService.UpdateStatusAsync(_userId, _scenario.Code, fr1.Id, SimulationTaskStatus.InReview, null));
        Assert.That(toReviewEx!.ReasonCode, Is.EqualTo("changes_requested_requires_resubmission"));
    }

    [Test]
    public async Task GetBoardAsync_BackfillsCompanionTeammateTicketsForLegacyEnrollments()
    {
        var now = DateTimeOffset.UtcNow;
        _db.SimulationTasks.Add(new SimulationTaskEntity
        {
            Id = Guid.NewGuid(),
            EnrollmentId = _enrollment.Id,
            UserId = _userId,
            ScenarioId = _scenario.Id,
            RequirementId = "FR-01",
            TaskKey = "TALA-104-1",
            Title = "Regular & Overtime",
            Description = "Existing legacy task",
            Status = SimulationTaskStatus.InProgress,
            OwnerKind = SimulationTaskOwnerKind.Learner,
            IsLearnerEligible = true,
            SortOrder = 1,
            DueAt = now.AddHours(1),
            AssignedAt = now,
            StatusChangedAt = now,
            CreatedAt = now,
            UpdatedAt = now
        });
        await _db.SaveChangesAsync();

        var board = await _taskService.GetBoardAsync(_userId, _scenario.Code);
        Assert.That(board, Is.Not.Null);
        Assert.Multiple(() =>
        {
            Assert.That(board!.Tasks.Count(t => t.OwnerKind == SimulationTaskOwnerKind.Teammate), Is.EqualTo(2));
            Assert.That(board.Tasks.Count(t => t.RequirementId == "FR-01"), Is.EqualTo(1));
            Assert.That(board.Tasks.Single(t => t.RequirementId == "FR-01").Status, Is.EqualTo(SimulationTaskStatus.InProgress));
        });
    }

    [Test]
    public async Task ScenarioContextService_ExcludesPausedEnrollmentsConsistently()
    {
        var contextService = new ScenarioContextService(_db);
        _enrollment.Status = EnrollmentStatus.Paused;
        await _db.SaveChangesAsync();

        var ctx = await contextService.GetContextAsync(_userId, _scenario.Code);
        var resolved = await contextService.ResolveEnrolledAsync(_userId, _scenario.Code);

        Assert.Multiple(() =>
        {
            Assert.That(ctx.Ongoing, Is.Empty);
            Assert.That(ctx.SelectedScenarioCode, Is.Null);
            Assert.That(resolved, Is.Null);
        });
    }

    private static TestRunResponse CreateTestResult(int passed, int total)
    {
        var tests = new List<TestCaseResultDto>();
        for (var i = 0; i < total; i++)
        {
            var isPass = i < passed;
            tests.Add(new TestCaseResultDto($"T0{i + 1}", $"Case {i + 1}", $"FR-0{i + 1}", isPass, 5, isPass ? "ok" : "failed"));
        }

        return new TestRunResponse(
            passed == total,
            true,
            false,
            false,
            passed,
            total - passed,
            total,
            tests,
            [],
            "",
            "",
            45,
            20,
            "fake",
            false);
    }

    private sealed class FakeScenarioService(ScenarioEntity scenario) : IScenarioService
    {
        public Task<ScenarioCatalogResponse> ListPublishedScenariosAsync(
            string? query,
            DifficultyLevel? difficulty,
            IReadOnlyCollection<string>? skills,
            string? roleTrack,
            Guid? userId = null,
            EnrollmentStatus? enrollmentStatus = null,
            CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<ScenarioDetailDto?> GetPublishedScenarioAsync(string idOrCode, Guid? userId = null, CancellationToken ct = default)
        {
            if (!string.Equals(idOrCode, scenario.Code, StringComparison.OrdinalIgnoreCase)
                && !string.Equals(idOrCode, scenario.Id.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return Task.FromResult<ScenarioDetailDto?>(null);
            }

            using var briefDoc = JsonDocument.Parse(scenario.ProjectBrief);
            using var starterDoc = JsonDocument.Parse(string.IsNullOrWhiteSpace(scenario.StarterFiles) ? "[]" : scenario.StarterFiles);
            var dto = new ScenarioDetailDto(
                scenario.Id,
                scenario.Code,
                scenario.Title,
                scenario.RoleTrack,
                scenario.DifficultyLevel.ToDbString(),
                scenario.SourceType.ToDbString(),
                scenario.XpReward,
                scenario.EstimatedMinutes,
                scenario.RequiredSkills,
                new("DevEx BPO", "Pasig", "BPO", "Payroll"),
                new("Core HR", "Senior .NET Engineer", "TALA-104", "Ship payroll."),
                briefDoc.RootElement.Clone(),
                starterDoc.RootElement.Clone(),
                null);
            return Task.FromResult<ScenarioDetailDto?>(dto);
        }

        public Task<ScenarioDetailDto?> GetScenarioForPreviewAsync(string idOrCode, CancellationToken ct = default) =>
            GetPublishedScenarioAsync(idOrCode, null, ct);
    }

    private sealed class FakeTestRunnerService : ITestRunnerService
    {
        public TestRunResponse NextResult { get; set; } = CreateTestResult(3, 3);

        public IReadOnlyList<WorkspaceFileDto> LoadStarterFiles(ScenarioDetailDto scenario) =>
        [
            new("Services/PayrollCalculator.cs", "// starter", false, true, 1)
        ];

        public IReadOnlyList<TestCaseMetadataDto> GetScenarioTestMetadata(string scenarioCode) =>
        [
            new("T01", "Regular", "FR-01"),
            new("T02", "Holiday", "FR-02"),
            new("T03", "Rounding", "FR-03")
        ];

        public IReadOnlyList<TestCaseMetadataDto> GetScenarioTestMetadata(ScenarioDetailDto scenario) =>
            GetScenarioTestMetadata(scenario.Code);

        public string LoadScenarioDiskAsset(string scenarioCode, string fileName) => string.Empty;

        public string ResolveTestSuiteSource(ScenarioDetailDto scenario) => string.Empty;

        public string ResolveSampleRunnerSource(ScenarioDetailDto scenario) => string.Empty;

        public Task<CodeRunResponse> RunScenarioCodeAsync(ScenarioDetailDto scenario, IReadOnlyList<CodeFileInput> files, CancellationToken ct = default) =>
            throw new NotSupportedException();

        public Task<TestRunResponse> RunScenarioTestsAsync(ScenarioDetailDto scenario, IReadOnlyList<CodeFileInput> files, CancellationToken ct = default) =>
            Task.FromResult(NextResult);

        public Task<(TestRunResponse? TestRun, CodeRunResponse? SampleRun)> ValidateDraftInRunnerAsync(
            string scenarioCode,
            IReadOnlyList<CodeFileInput> starterFiles,
            string? testSuiteSource,
            string? sampleRunnerSource,
            bool runSampleHarness,
            CancellationToken ct) =>
            throw new NotSupportedException();
    }
}
