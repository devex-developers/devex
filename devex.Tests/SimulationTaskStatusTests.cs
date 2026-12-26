using System.Reflection;
using devex.Controllers;
using devex.Filters;
using devex.Models;
using Microsoft.AspNetCore.Mvc;

namespace devex.Tests;

[TestFixture]
public sealed class SimulationTaskStatusTests
{
    [TestCase("todo", SimulationTaskStatus.Todo)]
    [TestCase("TO_DO", SimulationTaskStatus.Todo)]
    [TestCase(" to do ", SimulationTaskStatus.Todo)]
    [TestCase("in_progress", SimulationTaskStatus.InProgress)]
    [TestCase("in-progress", SimulationTaskStatus.InProgress)]
    [TestCase("In Progress", SimulationTaskStatus.InProgress)]
    [TestCase("in_review", SimulationTaskStatus.InReview)]
    [TestCase("in-review", SimulationTaskStatus.InReview)]
    [TestCase("In Review", SimulationTaskStatus.InReview)]
    [TestCase("done", SimulationTaskStatus.Done)]
    [TestCase("DONE", SimulationTaskStatus.Done)]
    public void TryNormalize_WithValidVariants_ReturnsCanonicalStatus(string input, string expected)
    {
        var ok = SimulationTaskStatus.TryNormalize(input, out var normalized);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(normalized, Is.EqualTo(expected));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    [TestCase("blocked")]
    [TestCase("completed")]
    public void TryNormalize_WithInvalidInput_ReturnsFalse(string? input)
    {
        var ok = SimulationTaskStatus.TryNormalize(input, out var normalized);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.False);
            Assert.That(normalized, Is.Empty);
        });
    }

    [TestCase(SimulationTaskStatus.Todo, "To Do")]
    [TestCase(SimulationTaskStatus.InProgress, "In Progress")]
    [TestCase(SimulationTaskStatus.InReview, "In Review")]
    [TestCase(SimulationTaskStatus.Done, "Done")]
    [TestCase("unknown", "To Do")]
    public void FormatLabel_ReturnsHumanReadableLabel(string status, string expected)
    {
        Assert.That(SimulationTaskStatus.FormatLabel(status), Is.EqualTo(expected));
    }

    [Test]
    public void SimulationTasksApiController_EnforcesLearnerAuthAndAntiforgeryOnWrite()
    {
        var controllerType = typeof(SimulationTasksApiController);
        var requireAuth = controllerType.GetCustomAttribute<RequireAuthAttribute>();
        var updateStatusMethod = controllerType.GetMethod(nameof(SimulationTasksApiController.UpdateStatus));
        var antiforgery = updateStatusMethod?.GetCustomAttribute<ValidateAntiForgeryTokenAttribute>();
        var timelineMethod = controllerType.GetMethod(nameof(SimulationTasksApiController.GetTimeline));

        Assert.Multiple(() =>
        {
            Assert.That(controllerType.IsSubclassOf(typeof(DevExApiControllerBase)), Is.True);
            Assert.That(requireAuth, Is.Not.Null);
            Assert.That(updateStatusMethod, Is.Not.Null);
            Assert.That(antiforgery, Is.Not.Null);
            Assert.That(timelineMethod, Is.Not.Null);
        });
    }

    [TestCase(null, null)]
    [TestCase("", null)]
    [TestCase("   ", null)]
    [TestCase("changes_requested", SimulationTaskSubStatus.ChangesRequested)]
    [TestCase("changes-requested", SimulationTaskSubStatus.ChangesRequested)]
    [TestCase("Changes Requested", SimulationTaskSubStatus.ChangesRequested)]
    [TestCase("blocked", SimulationTaskSubStatus.Blocked)]
    [TestCase("BLOCKED", SimulationTaskSubStatus.Blocked)]
    public void SubStatusTryNormalize_ValidInputs_ReturnsExpected(string? input, string? expected)
    {
        var ok = SimulationTaskSubStatus.TryNormalize(input, out var normalized);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(normalized, Is.EqualTo(expected));
            Assert.That(SimulationTaskSubStatus.IsValid(normalized), Is.True);
        });
    }

    [TestCase("pending")]
    [TestCase("in_review")]
    [TestCase("done")]
    public void SubStatusTryNormalize_InvalidInputs_ReturnsFalse(string input)
    {
        Assert.That(SimulationTaskSubStatus.TryNormalize(input, out _), Is.False);
    }

    [TestCase("unassigned", SimulationTaskOwnerKind.Unassigned)]
    [TestCase("learner", SimulationTaskOwnerKind.Learner)]
    [TestCase("TEAMMATE", SimulationTaskOwnerKind.Teammate)]
    public void OwnerKindTryNormalize_ValidInputs_ReturnsExpected(string input, string expected)
    {
        var ok = SimulationTaskOwnerKind.TryNormalize(input, out var normalized);

        Assert.Multiple(() =>
        {
            Assert.That(ok, Is.True);
            Assert.That(normalized, Is.EqualTo(expected));
            Assert.That(SimulationTaskOwnerKind.IsValid(normalized), Is.True);
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("bot")]
    public void OwnerKindTryNormalize_InvalidInputs_ReturnsFalse(string? input)
    {
        Assert.That(SimulationTaskOwnerKind.TryNormalize(input, out _), Is.False);
    }

    [TestCase(TaskChangeSource.Manual, true)]
    [TestCase(TaskChangeSource.Claim, true)]
    [TestCase(TaskChangeSource.AutoDraft, true)]
    [TestCase(TaskChangeSource.AutoSubmission, true)]
    [TestCase(TaskChangeSource.AutoPr, true)]
    [TestCase(TaskChangeSource.AutoChat, true)]
    [TestCase(TaskChangeSource.TeamScript, true)]
    [TestCase("unknown", false)]
    [TestCase(null, false)]
    public void TaskChangeSourceIsValid_ReturnsExpected(string? source, bool expected)
    {
        Assert.That(TaskChangeSource.IsValid(source), Is.EqualTo(expected));
    }
}
