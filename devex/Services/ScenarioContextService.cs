using System.Text.Json;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;

namespace devex.Services;

public sealed record ScenarioContextItemDto(
    string ScenarioCode,
    string TicketId,
    string Title,
    string EnrollmentStatus,
    bool IsCompleted);

public sealed record ScenarioContextResponse(
    string? SelectedScenarioCode,
    bool IsReadOnlyArchive,
    IReadOnlyList<ScenarioContextItemDto> Ongoing,
    IReadOnlyList<ScenarioContextItemDto> Completed);

public sealed record SetScenarioContextRequest(string? ScenarioCode);

public sealed class ScenarioContextService
{
    public const string CookieName = "devex_active_scenario";

    private readonly AppDbContext _db;

    public ScenarioContextService(AppDbContext db)
    {
        _db = db;
    }

    public async Task<ScenarioContextResponse> GetContextAsync(
        Guid userId,
        string? explicitCode,
        CancellationToken ct = default)
    {
        var enrollments = await _db.SimulationEnrollments
            .AsNoTracking()
            .Where(e => e.UserId == userId
                        && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed)
                        && e.Scenario != null
                        && e.Scenario.IsPublished)
            .OrderByDescending(e => e.UpdatedAt)
            .Select(e => new
            {
                e.Status,
                Code = e.Scenario!.Code,
                Title = e.Scenario.Title,
                TeamContext = e.Scenario.TeamContext
            })
            .ToListAsync(ct);

        var items = enrollments
            .Select(e => new ScenarioContextItemDto(
                e.Code,
                ExtractTicketId(e.TeamContext, e.Code),
                e.Title,
                e.Status.ToDbString(),
                e.Status == EnrollmentStatus.Completed))
            .ToList();

        var ongoing = items.Where(i => !i.IsCompleted).ToList();
        var completed = items.Where(i => i.IsCompleted).ToList();

        ScenarioContextItemDto? selected = null;
        if (!string.IsNullOrWhiteSpace(explicitCode))
        {
            selected = items.FirstOrDefault(i =>
                string.Equals(i.ScenarioCode, explicitCode.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        selected ??= ongoing.FirstOrDefault() ?? completed.FirstOrDefault();

        return new ScenarioContextResponse(
            selected?.ScenarioCode,
            selected?.IsCompleted ?? false,
            ongoing,
            completed);
    }

    public async Task<ScenarioContextItemDto?> ResolveEnrolledAsync(
        Guid userId,
        string scenarioCode,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scenarioCode))
        {
            return null;
        }

        var normalized = scenarioCode.Trim().ToUpperInvariant();
        var match = await _db.SimulationEnrollments
            .AsNoTracking()
            .Where(e => e.UserId == userId
                        && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Completed)
                        && e.Scenario != null
                        && e.Scenario.IsPublished
                        && e.Scenario.Code.ToUpper() == normalized)
            .Select(e => new
            {
                e.Status,
                Code = e.Scenario!.Code,
                Title = e.Scenario.Title,
                TeamContext = e.Scenario.TeamContext
            })
            .FirstOrDefaultAsync(ct);

        if (match is null)
        {
            return null;
        }

        return new ScenarioContextItemDto(
            match.Code,
            ExtractTicketId(match.TeamContext, match.Code),
            match.Title,
            match.Status.ToDbString(),
            match.Status == EnrollmentStatus.Completed);
    }

    public static void WriteCookie(HttpResponse response, string scenarioCode)
    {
        response.Cookies.Append(CookieName, scenarioCode, new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Secure = response.HttpContext.Request.IsHttps,
            Path = "/",
            MaxAge = TimeSpan.FromDays(30)
        });
    }

    private static string ExtractTicketId(string? teamContextJson, string fallbackCode)
    {
        if (string.IsNullOrWhiteSpace(teamContextJson))
        {
            return fallbackCode;
        }

        try
        {
            using var doc = JsonDocument.Parse(teamContextJson);
            if (doc.RootElement.ValueKind == JsonValueKind.Object
                && doc.RootElement.TryGetProperty("ticketId", out var el)
                && el.ValueKind == JsonValueKind.String)
            {
                var val = el.GetString()?.Trim();
                if (!string.IsNullOrEmpty(val)) return val;
            }
        }
        catch (JsonException)
        {
            //fall back
        }

        return fallbackCode;
    }
}
