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

        Assert.Multiple(() =>
        {
            Assert.That(controllerType.IsSubclassOf(typeof(DevExApiControllerBase)), Is.True);
            Assert.That(requireAuth, Is.Not.Null);
            Assert.That(updateStatusMethod, Is.Not.Null);
            Assert.That(antiforgery, Is.Not.Null);
        });
    }
}
