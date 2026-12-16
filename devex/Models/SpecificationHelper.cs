using System.Net;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Html;

namespace devex.Models;

public sealed record ParsedRequirementItem(
    string Id,
    string Title,
    string Description,
    IReadOnlyList<string> AcceptanceCriteria);

public sealed record ParsedConstraintItem(
    string Category,
    string Severity,
    string Rule);

public sealed record ParsedSpecification(
    string Overview,
    IReadOnlyList<ParsedRequirementItem> Requirements,
    IReadOnlyList<ParsedConstraintItem> Constraints);

/// <summary>
/// Normalizes scenario project_brief JSON into strongly typed specification sections
/// with deterministic constraint severity and category classification.
/// </summary>
public static partial class SpecificationHelper
{
    /// <summary>
    /// Safely formats specification prose by HTML-encoding raw text and wrapping
    /// domain parameters, percentages, durations, time windows, and C# identifiers
    /// in <code class="dx-ws-inline-code"> elements while preserving exact text.
    /// </summary>
    public static IHtmlContent FormatRichText(string? rawText)
    {
        if (string.IsNullOrWhiteSpace(rawText))
        {
            return HtmlString.Empty;
        }

        var sb = new StringBuilder(rawText.Length + 64);
        var lastIndex = 0;

        foreach (Match match in TechnicalTokenRegex().Matches(rawText))
        {
            if (match.Index > lastIndex)
            {
                sb.Append(WebUtility.HtmlEncode(rawText.AsSpan(lastIndex, match.Index - lastIndex).ToString()));
            }

            sb.Append("<code class=\"dx-ws-inline-code\">");
            sb.Append(WebUtility.HtmlEncode(match.Value));
            sb.Append("</code>");
            lastIndex = match.Index + match.Length;
        }

        if (lastIndex < rawText.Length)
        {
            sb.Append(WebUtility.HtmlEncode(rawText.AsSpan(lastIndex).ToString()));
        }

        return new HtmlString(sb.ToString());
    }

    [GeneratedRegex(
        @"\b\d{1,2}:\d{2}\s*(?:AM|PM)\s*[–-]\s*\d{1,2}:\d{2}\s*(?:AM|PM)\b" +
        @"|\b[A-Z]{2,}(?:\|[A-Z]{2,})+\b" +
        @"|\bHTTP\s+\d{3}(?:\s+[A-Z][a-zA-Z]+)?\b|\bIdempotency-Key\b|\bPost-Redirect-Get\b|\bPRG\b|\bEF\s+Core\b" +
        @"|(?:\b[A-Z][A-Za-z0-9_]*\s*)?(?:<=|>=|<|>)\s*\d+(?:-(?:hour|minute)|\s*(?:hrs?|hours?|min|minutes?|units?))?\b" +
        @"|\b\d+(?:\.\d+)?%" +
        @"|\b\d+-(?:hour|minute|attempt)\b" +
        @"|\b[A-Z][A-Za-z0-9_]*(?:\.[A-Z][A-Za-z0-9_]*)+\b|\b[A-Z][a-z0-9]+(?:[A-Z][A-Za-z0-9]*)+\b" +
        @"|\b(?:INBOUND|OUTBOUND|ADJUSTMENT|LINQ|SKUs?|MVC|decimal|async/await)\b" +
        @"|\b\d+(?:\.\d+)?\b",
        RegexOptions.CultureInvariant)]
    private static partial Regex TechnicalTokenRegex();
    public static ParsedSpecification Parse(JsonElement projectBrief)
    {
        if (projectBrief.ValueKind != JsonValueKind.Object)
        {
            return new ParsedSpecification(string.Empty, [], []);
        }

        var overview = GetString(projectBrief, "overview");
        var requirements = ParseRequirements(projectBrief);
        var constraints = ParseConstraints(projectBrief);

        return new ParsedSpecification(overview, requirements, constraints);
    }

    private static IReadOnlyList<ParsedRequirementItem> ParseRequirements(JsonElement root)
    {
        if (!root.TryGetProperty("functionalRequirements", out var reqsProp)
            || reqsProp.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var items = new List<ParsedRequirementItem>();
        var index = 1;
        foreach (var req in reqsProp.EnumerateArray())
        {
            if (req.ValueKind != JsonValueKind.Object)
            {
                continue;
            }

            var id = GetString(req, "id");
            if (string.IsNullOrWhiteSpace(id))
            {
                id = $"FR-{index:00}";
            }

            var title = GetString(req, "title");
            if (string.IsNullOrWhiteSpace(title))
            {
                title = "Requirement";
            }

            var description = GetString(req, "description");
            var criteria = new List<string>();
            if (req.TryGetProperty("acceptanceCriteria", out var acProp)
                && acProp.ValueKind == JsonValueKind.Array)
            {
                foreach (var ac in acProp.EnumerateArray())
                {
                    if (ac.ValueKind == JsonValueKind.String)
                    {
                        var text = ac.GetString();
                        if (!string.IsNullOrWhiteSpace(text))
                        {
                            criteria.Add(text.Trim());
                        }
                    }
                }
            }

            items.Add(new ParsedRequirementItem(id, title, description, criteria));
            index++;
        }

        return items;
    }

    private static IReadOnlyList<ParsedConstraintItem> ParseConstraints(JsonElement root)
    {
        if (!root.TryGetProperty("constraints", out var cProp)
            || cProp.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var items = new List<ParsedConstraintItem>();
        foreach (var c in cProp.EnumerateArray())
        {
            if (c.ValueKind == JsonValueKind.String)
            {
                var rule = c.GetString()?.Trim();
                if (!string.IsNullOrEmpty(rule))
                {
                    items.Add(ClassifyConstraint(rule));
                }
            }
            else if (c.ValueKind == JsonValueKind.Object)
            {
                var rule = GetString(c, "rule");
                if (string.IsNullOrWhiteSpace(rule))
                {
                    rule = GetString(c, "description");
                }

                if (string.IsNullOrWhiteSpace(rule))
                {
                    continue;
                }

                var inferred = ClassifyConstraint(rule);
                var category = GetString(c, "category");
                var severity = GetString(c, "severity");

                items.Add(new ParsedConstraintItem(
                    string.IsNullOrWhiteSpace(category) ? inferred.Category : category.Trim().ToUpperInvariant(),
                    string.IsNullOrWhiteSpace(severity) ? inferred.Severity : severity.Trim().ToLowerInvariant(),
                    rule));
            }
        }

        return items;
    }

    public static ParsedConstraintItem ClassifyConstraint(string rule)
    {
        var lower = rule.ToLowerInvariant();

        var isHard = lower.Contains("do not", StringComparison.Ordinal)
            || lower.Contains("must not", StringComparison.Ordinal)
            || lower.Contains("never", StringComparison.Ordinal)
            || lower.Contains("preserve", StringComparison.Ordinal)
            || lower.Contains("reject", StringComparison.Ordinal)
            || lower.Contains("prevent", StringComparison.Ordinal)
            || lower.Contains("block", StringComparison.Ordinal)
            || lower.Contains("without", StringComparison.Ordinal);

        var severity = isHard ? "hard" : "standard";

        string category;
        if (lower.Contains("decimal", StringComparison.Ordinal)
            || lower.Contains("midpointrounding", StringComparison.Ordinal)
            || lower.Contains("round", StringComparison.Ordinal))
        {
            category = "PRECISION";
        }
        else if (lower.Contains("async", StringComparison.Ordinal)
            || lower.Contains("await", StringComparison.Ordinal)
            || lower.Contains("cancellationtoken", StringComparison.Ordinal)
            || lower.Contains("concurrency", StringComparison.Ordinal))
        {
            category = "CONCURRENCY";
        }
        else if (lower.Contains("signature", StringComparison.Ordinal)
            || lower.Contains("public", StringComparison.Ordinal)
            || lower.Contains("route", StringComparison.Ordinal)
            || lower.Contains("mvc", StringComparison.Ordinal)
            || lower.Contains("idempotency", StringComparison.Ordinal))
        {
            category = "CONTRACT";
        }
        else if (lower.Contains("memory", StringComparison.Ordinal)
            || lower.Contains("sequential", StringComparison.Ordinal)
            || lower.Contains("linq", StringComparison.Ordinal)
            || lower.Contains("performance", StringComparison.Ordinal))
        {
            category = "RUNTIME";
        }
        else if (lower.Contains("security", StringComparison.Ordinal)
            || lower.Contains("auth", StringComparison.Ordinal))
        {
            category = "SECURITY";
        }
        else
        {
            category = "CONSTRAINT";
        }

        return new ParsedConstraintItem(category, severity, rule);
    }

    private static string GetString(JsonElement element, string propertyName)
    {
        if (element.ValueKind == JsonValueKind.Object
            && element.TryGetProperty(propertyName, out var prop)
            && prop.ValueKind == JsonValueKind.String)
        {
            return prop.GetString()?.Trim() ?? string.Empty;
        }

        return string.Empty;
    }
}
