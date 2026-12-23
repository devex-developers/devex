using System.Text.Json;
using devex.Models;

namespace devex.Tests;

[TestFixture]
public sealed class SpecificationHelperTests
{
    [Test]
    public void Parse_WithNonObjectJson_ReturnsEmptySpecification()
    {
        using var doc = JsonDocument.Parse("[]");

        var spec = SpecificationHelper.Parse(doc.RootElement);

        Assert.Multiple(() =>
        {
            Assert.That(spec.Overview, Is.Empty);
            Assert.That(spec.Requirements, Is.Empty);
            Assert.That(spec.Constraints, Is.Empty);
        });
    }

    [Test]
    public void Parse_WithRequirementsAndFallbacks_NormalizesIdsTitlesAndCriteria()
    {
        using var doc = JsonDocument.Parse("""
            {
              "overview": "  Build a resilient order workflow. ",
              "functionalRequirements": [
                {
                  "id": "FR-10",
                  "title": "Calculate totals",
                  "description": "Compute subtotal and tax.",
                  "acceptanceCriteria": ["  Uses decimal math ", "", 123, "Handles zero qty"]
                },
                {
                  "description": "Implicit ID and title."
                },
                "ignored-non-object"
              ]
            }
            """);

        var spec = SpecificationHelper.Parse(doc.RootElement);

        Assert.That(spec.Overview, Is.EqualTo("Build a resilient order workflow."));
        Assert.That(spec.Requirements, Has.Count.EqualTo(2));
        Assert.Multiple(() =>
        {
            Assert.That(spec.Requirements[0].Id, Is.EqualTo("FR-10"));
            Assert.That(spec.Requirements[0].Title, Is.EqualTo("Calculate totals"));
            Assert.That(spec.Requirements[0].AcceptanceCriteria, Is.EqualTo(new[] { "Uses decimal math", "Handles zero qty" }));

            Assert.That(spec.Requirements[1].Id, Is.EqualTo("FR-02"));
            Assert.That(spec.Requirements[1].Title, Is.EqualTo("Requirement"));
            Assert.That(spec.Requirements[1].AcceptanceCriteria, Is.Empty);
        });
    }

    [Test]
    public void Parse_WithStringAndObjectConstraints_RespectsOverridesAndInferredMetadata()
    {
        using var doc = JsonDocument.Parse("""
            {
              "constraints": [
                "Must not modify public method signatures.",
                {
                  "rule": "Use decimal rounding for currency.",
                  "category": "finance",
                  "severity": "HARD"
                },
                {
                  "description": "Prefer async/await for database calls."
                },
                {
                  "rule": "   "
                }
              ]
            }
            """);

        var spec = SpecificationHelper.Parse(doc.RootElement);

        Assert.That(spec.Constraints, Has.Count.EqualTo(3));
        Assert.Multiple(() =>
        {
            Assert.That(spec.Constraints[0].Category, Is.EqualTo("CONTRACT"));
            Assert.That(spec.Constraints[0].Severity, Is.EqualTo("hard"));

            Assert.That(spec.Constraints[1].Category, Is.EqualTo("FINANCE"));
            Assert.That(spec.Constraints[1].Severity, Is.EqualTo("hard"));

            Assert.That(spec.Constraints[2].Category, Is.EqualTo("CONCURRENCY"));
            Assert.That(spec.Constraints[2].Severity, Is.EqualTo("standard"));
        });
    }

    [TestCase("Use decimal with MidpointRounding.AwayFromZero.", "PRECISION", "standard")]
    [TestCase("Never block on async calls; pass CancellationToken.", "CONCURRENCY", "hard")]
    [TestCase("Preserve public MVC route and Idempotency-Key handling.", "CONTRACT", "hard")]
    [TestCase("Keep memory usage low with sequential LINQ processing.", "RUNTIME", "standard")]
    [TestCase("Reject requests without valid auth credentials.", "SECURITY", "hard")]
    [TestCase("Log structured audit entries for each action.", "CONSTRAINT", "standard")]
    public void ClassifyConstraint_InfersExpectedCategoryAndSeverity(
        string rule,
        string expectedCategory,
        string expectedSeverity)
    {
        var item = SpecificationHelper.ClassifyConstraint(rule);

        Assert.Multiple(() =>
        {
            Assert.That(item.Category, Is.EqualTo(expectedCategory));
            Assert.That(item.Severity, Is.EqualTo(expectedSeverity));
            Assert.That(item.Rule, Is.EqualTo(rule));
        });
    }

    [TestCase(null)]
    [TestCase("")]
    [TestCase("   ")]
    public void FormatRichText_WithNullOrWhitespace_ReturnsEmptyHtml(string? input)
    {
        var html = SpecificationHelper.FormatRichText(input).ToString();

        Assert.That(html, Is.Empty);
    }

    [Test]
    public void FormatRichText_HtmlEncodesUnsafeInputAndWrapsTechnicalTokens()
    {
        var input = "Apply 15% tax via InvoiceCalculator & reject <script>alert(1)</script> when qty <= 5.";

        var html = SpecificationHelper.FormatRichText(input).ToString()!;

        Assert.Multiple(() =>
        {
            Assert.That(html, Does.Not.Contain("<script>"));
            Assert.That(html, Does.Contain("&lt;script&gt;"));
            Assert.That(html, Does.Contain("&amp;"));
            Assert.That(html, Does.Contain("<code class=\"dx-ws-inline-code\">15%</code>"));
            Assert.That(html, Does.Contain("<code class=\"dx-ws-inline-code\">InvoiceCalculator</code>"));
            Assert.That(html, Does.Contain("<code class=\"dx-ws-inline-code\">&lt;= 5</code>"));
        });
    }

    [Test]
    public void FormatRichText_WrapsHttpStatusAndTimeWindows()
    {
        var input = "Return HTTP 409 Conflict during 9:00 AM - 5:00 PM using Idempotency-Key.";

        var html = SpecificationHelper.FormatRichText(input).ToString()!;

        Assert.Multiple(() =>
        {
            Assert.That(html, Does.Contain("<code class=\"dx-ws-inline-code\">HTTP 409 Conflict</code>"));
            Assert.That(html, Does.Contain("<code class=\"dx-ws-inline-code\">9:00 AM - 5:00 PM</code>"));
            Assert.That(html, Does.Contain("<code class=\"dx-ws-inline-code\">Idempotency-Key</code>"));
        });
    }
}
