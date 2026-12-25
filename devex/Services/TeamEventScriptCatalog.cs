using System.Text.Json;
using devex.Data.Entities;
using devex.Models;

namespace devex.Services;

/// <summary>
/// Resolves persona rosters and scripted event templates per scenario,
/// supporting C#-backed defaults plus optional `scenarios.team_context.teamScripts` JSONB overrides.
/// </summary>
public static class TeamEventScriptCatalog
{
    public sealed record CustomPersonaScript(
        string Id,
        TeamPersonaDto Persona,
        string? KickoffMessage);

    public sealed record CompanionTicketTemplate(
        string RequirementId,
        string Title,
        string Description,
        TeamPersonaDto Assignee,
        string InitialStatus);

    public static IReadOnlyList<CompanionTicketTemplate> GetCompanionTickets(
        ScenarioEntity scenario,
        ScenarioTeamContextDto teamContext,
        ScenarioCompanyContextDto companyContext)
    {
        var profile = ResolveProfile(scenario, teamContext, companyContext);
        var ticketId = string.IsNullOrWhiteSpace(teamContext.TicketId) ? scenario.Code : teamContext.TicketId;

        return
        [
            new CompanionTicketTemplate(
                "TEAM-01",
                $"Review architecture & contract for {ticketId}",
                $"Teammate task: align interfaces, edge cases, and PR review notes for {scenario.Title}.",
                profile.TechLead,
                SimulationTaskStatus.Todo),
            new CompanionTicketTemplate(
                "TEAM-02",
                $"Verify regression suite for {ticketId}",
                $"Teammate task: run automated verification and check boundary cases once code is ready for review.",
                profile.QaTester,
                SimulationTaskStatus.Todo)
        ];
    }

    public sealed record BlockedHintRule(
        IReadOnlyList<string> Keywords,
        string Reply,
        string? SpeakerId = null);

    public sealed record ScenarioScriptProfile(
        TeamPersonaDto ProjectManager,
        TeamPersonaDto TechLead,
        TeamPersonaDto QaTester,
        string KickoffPm,
        string KickoffLead,
        string FirstDraftSaved,
        string Paused,
        string Resumed,
        string CompileError,
        string TestsFailed,
        string TestsPartial,
        string AllTestsPassedQa,
        string AllTestsPassedLead,
        IReadOnlyList<string> ReplyOnTrack,
        string ReplyReadyPassed,
        string ReplyReadyIncomplete,
        IReadOnlyList<BlockedHintRule> BlockedHints,
        IReadOnlyList<string> BlockedFallbackHints,
        IReadOnlyList<CustomPersonaScript>? CustomPersonas = null)
    {
        public IReadOnlyList<CustomPersonaScript> ExtraPersonas => CustomPersonas ?? [];
    }

    public static ScenarioScriptProfile ResolveProfile(
        ScenarioEntity scenario,
        ScenarioTeamContextDto teamContext,
        ScenarioCompanyContextDto companyContext)
    {
        var baseProfile = BuildBuiltInProfile(scenario.Code, teamContext, companyContext);
        return ApplyTeamScriptOverrides(baseProfile, scenario.TeamContext, teamContext);
    }

    private static ScenarioScriptProfile ApplyTeamScriptOverrides(
        ScenarioScriptProfile baseProfile,
        string? rawTeamContextJson,
        ScenarioTeamContextDto teamContext)
    {
        if (string.IsNullOrWhiteSpace(rawTeamContextJson))
        {
            return baseProfile;
        }

        try
        {
            using var doc = JsonDocument.Parse(rawTeamContextJson);
            if (doc.RootElement.ValueKind != JsonValueKind.Object
                || !doc.RootElement.TryGetProperty("teamScripts", out var scripts)
                || scripts.ValueKind != JsonValueKind.Object)
            {
                return baseProfile;
            }

            static string? ReadOpt(JsonElement obj, string prop)
            {
                if (obj.TryGetProperty(prop, out var el) && el.ValueKind == JsonValueKind.String)
                {
                    var val = el.GetString()?.Trim();
                    return string.IsNullOrEmpty(val) ? null : val;
                }
                return null;
            }

            var pmName = ReadOpt(scripts, "pmName") ?? baseProfile.ProjectManager.Name;
            var pmTitle = ReadOpt(scripts, "pmTitle") ?? baseProfile.ProjectManager.Title;
            var leadName = ReadOpt(scripts, "leadName") ?? baseProfile.TechLead.Name;
            var leadTitle = ReadOpt(scripts, "leadTitle")
                ?? (string.IsNullOrWhiteSpace(teamContext.LeadRole) ? baseProfile.TechLead.Title : teamContext.LeadRole);
            var qaName = ReadOpt(scripts, "qaName") ?? baseProfile.QaTester.Name;
            var qaTitle = ReadOpt(scripts, "qaTitle") ?? baseProfile.QaTester.Title;

            var pm = new TeamPersonaDto(TeamFeedConstants.PersonaRoles.ProjectManager, pmName, pmTitle, ComputeInitials(pmName));
            var lead = new TeamPersonaDto(TeamFeedConstants.PersonaRoles.TechLead, leadName, leadTitle, ComputeInitials(leadName));
            var qa = new TeamPersonaDto(TeamFeedConstants.PersonaRoles.QaTester, qaName, qaTitle, ComputeInitials(qaName));

            var customPersonas = new List<CustomPersonaScript>();
            if (scripts.TryGetProperty("customPersonas", out var cpEl) && cpEl.ValueKind == JsonValueKind.Array)
            {
                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var idx = 0;
                foreach (var item in cpEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    var cpName = ReadOpt(item, "name");
                    if (string.IsNullOrEmpty(cpName)) continue;

                    idx++;
                    var rawId = ReadOpt(item, "id");
                    var cpId = string.IsNullOrWhiteSpace(rawId) ? $"custom-{idx}" : rawId;
                    if (!seenIds.Add(cpId)) cpId = $"custom-{idx}";

                    var cpTitle = ReadOpt(item, "title") ?? "Teammate";
                    var cpKickoff = ReadOpt(item, "kickoffMessage");
                    var cpDto = new TeamPersonaDto(
                        TeamFeedConstants.PersonaRoles.Teammate,
                        cpName,
                        cpTitle,
                        ComputeInitials(cpName));

                    customPersonas.Add(new CustomPersonaScript(cpId, cpDto, cpKickoff));
                    if (customPersonas.Count >= 6) break;
                }
            }

            IReadOnlyList<BlockedHintRule> blockedHints = baseProfile.BlockedHints;
            if (scripts.TryGetProperty("blockedHints", out var hintsEl) && hintsEl.ValueKind == JsonValueKind.Array)
            {
                var parsedHints = new List<BlockedHintRule>();
                foreach (var item in hintsEl.EnumerateArray())
                {
                    if (item.ValueKind != JsonValueKind.Object) continue;
                    var reply = ReadOpt(item, "reply");
                    if (string.IsNullOrEmpty(reply)) continue;

                    var keywords = new List<string>();
                    if (item.TryGetProperty("keywords", out var kwEl) && kwEl.ValueKind == JsonValueKind.Array)
                    {
                        foreach (var kw in kwEl.EnumerateArray())
                        {
                            if (kw.ValueKind == JsonValueKind.String)
                            {
                                var k = kw.GetString()?.Trim();
                                if (!string.IsNullOrEmpty(k)) keywords.Add(k);
                            }
                        }
                    }

                    if (keywords.Count > 0)
                    {
                        var speakerId = ReadOpt(item, "speakerId");
                        parsedHints.Add(new BlockedHintRule(keywords, reply, speakerId));
                    }
                }

                blockedHints = parsedHints;
            }

            return baseProfile with
            {
                ProjectManager = pm,
                TechLead = lead,
                QaTester = qa,
                KickoffPm = ReadOpt(scripts, "kickoffPm") ?? baseProfile.KickoffPm,
                KickoffLead = ReadOpt(scripts, "kickoffLead") ?? baseProfile.KickoffLead,
                FirstDraftSaved = ReadOpt(scripts, "firstDraftSaved") ?? baseProfile.FirstDraftSaved,
                AllTestsPassedLead = ReadOpt(scripts, "allTestsPassedLead") ?? baseProfile.AllTestsPassedLead,
                BlockedHints = blockedHints,
                CustomPersonas = customPersonas
            };
        }
        catch (JsonException)
        {
            return baseProfile;
        }
    }

    public static string Interpolate(
        string template,
        ScenarioEntity scenario,
        ScenarioTeamContextDto teamContext,
        ScenarioCompanyContextDto companyContext,
        int passedCount = 0,
        int totalCount = 0,
        string? firstDiagnostic = null)
    {
        return template
            .Replace("{ScenarioCode}", scenario.Code, StringComparison.Ordinal)
            .Replace("{ScenarioTitle}", scenario.Title, StringComparison.Ordinal)
            .Replace("{CompanyName}", companyContext.Name, StringComparison.Ordinal)
            .Replace("{SquadName}", teamContext.SquadName, StringComparison.Ordinal)
            .Replace("{TicketId}", teamContext.TicketId, StringComparison.Ordinal)
            .Replace("{LeadRole}", teamContext.LeadRole, StringComparison.Ordinal)
            .Replace("{SprintGoal}", teamContext.SprintGoal, StringComparison.Ordinal)
            .Replace("{PassedCount}", passedCount.ToString(), StringComparison.Ordinal)
            .Replace("{TotalCount}", totalCount.ToString(), StringComparison.Ordinal)
            .Replace("{FirstDiagnostic}", firstDiagnostic ?? "a compiler error", StringComparison.Ordinal);
    }

    public static TeamPersonaDto ResolveSpeaker(ScenarioScriptProfile profile, string? speakerId)
    {
        if (string.IsNullOrWhiteSpace(speakerId))
        {
            return profile.TechLead;
        }

        var key = speakerId.Trim();
        if (string.Equals(key, TeamFeedConstants.PersonaRoles.ProjectManager, StringComparison.OrdinalIgnoreCase))
            return profile.ProjectManager;
        if (string.Equals(key, TeamFeedConstants.PersonaRoles.TechLead, StringComparison.OrdinalIgnoreCase))
            return profile.TechLead;
        if (string.Equals(key, TeamFeedConstants.PersonaRoles.QaTester, StringComparison.OrdinalIgnoreCase))
            return profile.QaTester;

        var custom = profile.ExtraPersonas.FirstOrDefault(
            c => string.Equals(c.Id, key, StringComparison.OrdinalIgnoreCase));
        return custom?.Persona ?? profile.TechLead;
    }

    public static (TeamPersonaDto Responder, string? Reply) MatchBlockedReplyWithSpeaker(
        ScenarioScriptProfile profile,
        string? summary,
        string? blockers,
        int priorBlockedCount)
    {
        var combined = $"{summary ?? string.Empty} {blockers ?? string.Empty}".Trim();
        if (!string.IsNullOrEmpty(combined))
        {
            foreach (var rule in profile.BlockedHints)
            {
                if (rule.Keywords.Any(k => combined.Contains(k, StringComparison.OrdinalIgnoreCase)))
                {
                    return (ResolveSpeaker(profile, rule.SpeakerId), rule.Reply);
                }
            }
        }

        if (profile.BlockedFallbackHints.Count == 0)
        {
            return (profile.TechLead, null);
        }

        var index = Math.Abs(priorBlockedCount) % profile.BlockedFallbackHints.Count;
        return (profile.TechLead, profile.BlockedFallbackHints[index]);
    }

    public static string? MatchBlockedReply(
        ScenarioScriptProfile profile,
        string? summary,
        string? blockers,
        int priorBlockedCount) =>
        MatchBlockedReplyWithSpeaker(profile, summary, blockers, priorBlockedCount).Reply;

    public static string ComputeInitials(string name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return "TM";
        }

        var parts = name
            .Replace("Dr.", "", StringComparison.OrdinalIgnoreCase)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        var initials = string.Concat(parts.Take(2).Select(p => char.ToUpperInvariant(p[0])));
        return string.IsNullOrEmpty(initials) ? "TM" : initials;
    }

    public static string GetTriggerLabel(string? triggerType, JsonElement metadata) => string.Empty;

    private static ScenarioScriptProfile BuildBuiltInProfile(
        string code,
        ScenarioTeamContextDto team,
        ScenarioCompanyContextDto company)
    {
        var leadTitle = string.IsNullOrWhiteSpace(team.LeadRole) ? "Senior .NET Engineer" : team.LeadRole;

        return code.Trim().ToUpperInvariant() switch
        {
            "SCEN-CS-001" => new ScenarioScriptProfile(
                ProjectManager: new(TeamFeedConstants.PersonaRoles.ProjectManager, "Victoria Narte", "Project Manager", "VN"),
                TechLead: new(TeamFeedConstants.PersonaRoles.TechLead, "Izeah Arquillano", leadTitle, "IA"),
                QaTester: new(TeamFeedConstants.PersonaRoles.QaTester, "Nova Santos", "QA Automation Engineer", "NS"),
                KickoffPm:
                    $"Hey, {team.TicketId} is assigned to you for this sprint. Payroll cut-off is coming up: {team.SprintGoal} Post updates here if you get stuck.",
                KickoffLead:
                    $"Hi, I'm Izeah. Open Services/PayrollCalculator.cs and Models/ShiftRecord.cs in the workspace. Use decimal for all money math, and watch the holiday rates and 8-hour night diff cap.",
                FirstDraftSaved:
                    $"Saw your first save on {team.TicketId}. Make sure the final payout rounds to 2 decimal places with MidpointRounding.AwayFromZero.",
                Paused:
                    $"Marked {team.TicketId} as paused. Your draft is saved, so pick it up whenever you're back.",
                Resumed:
                    $"Welcome back. Continue in Services/PayrollCalculator.cs and run the tests (`⇧⌘↵`) to check where you're at.",
                CompileError:
                    "Build failed on {FirstDiagnostic}. Check the Problems tab for the exact line, then fix and re-run.",
                TestsFailed:
                    $"Ran the payroll tests for {team.TicketId}: 0/{{TotalCount}} passed. Open the Tests tab to see expected vs. actual payouts, starting with regular and overtime hours.",
                TestsPartial:
                    "{PassedCount}/{TotalCount} payroll tests passing on {TicketId}. Check the remaining failures in the Tests tab (usually holiday OT 260% or input validation).",
                AllTestsPassedQa:
                    "All {TotalCount}/{TotalCount} payroll tests passed. Regular, overtime, holiday, night diff, and validation checks are all green.",
                AllTestsPassedLead:
                    $"All tests are passing on {team.TicketId}. Open a pull request in the Workspace when you're ready for code review.",
                ReplyOnTrack:
                [
                    $"Thanks for the update on {team.TicketId}. Keep going.",
                    $"Noted. Let us know if you hit any blockers."
                ],
                ReplyReadyPassed:
                    $"Thanks for the heads-up! Go ahead and open your pull request for {team.TicketId} in the Workspace and I'll review the diff.",
                ReplyReadyIncomplete:
                    $"Saw your Ready for Review post on {team.TicketId}, but not all unit tests are passing yet. Run `✓ Test` in the workspace first.",
                BlockedHints:
                [
                    new(["round", "decimal", "midpoint", "awayfromzero", "precision", "centavo"],
                        "Use `decimal` literals (`1.25m`, `2.00m`, `2.60m`, `0.10m`) and call `Math.Round(total, 2, MidpointRounding.AwayFromZero)` at the end."),
                    new(["holiday", "200", "260", "overtime", "ot", "8"],
                        "Split hours at 8: `baseHours = Math.Min(hoursWorked, 8m)` and `otHours = Math.Max(0m, hoursWorked - 8m)`. Regular holidays use `2.00m` base and `2.60m` OT."),
                    new(["night", "diff", "10%", "differential", "cap"],
                        "Cap night hours at `Math.Min(nightHours, 8m)` and add `0.10m * hourlyRate * cappedNightHours`."),
                    new(["exception", "negative", "24", "argument", "outofrange", "validation", "t0"],
                        "Throw `ArgumentOutOfRangeException` if `hourlyRate < 0`, `hoursWorked < 0 || hoursWorked > 24`, or `nightHours < 0 || nightHours > hoursWorked`.")
                ],
                BlockedFallbackHints:
                [
                    "Validate inputs first (`ArgumentOutOfRangeException` for negative rates or >24h shifts) before computing pay.",
                    "Keep base pay (<= 8h), overtime (> 8h), and night diff (<= 8h at 10% of HourlyRate) separate, then sum and round.",
                    "Run `✓ Test` and filter to 'Failed only' to compare expected vs. actual payouts."
                ]),

            "SCEN-CS-002" => new ScenarioScriptProfile(
                ProjectManager: new(TeamFeedConstants.PersonaRoles.ProjectManager, "Patty Ting", "Technical Project Manager", "PT"),
                TechLead: new(TeamFeedConstants.PersonaRoles.TechLead, "Andi Lim", leadTitle, "AL"),
                QaTester: new(TeamFeedConstants.PersonaRoles.QaTester, "Mico Harina", "QA Systems Analyst", "MH"),
                KickoffPm:
                    $"Hey, {team.TicketId} is yours for {company.Name}. {team.SprintGoal} Post updates here as you go.",
                KickoffLead:
                    $"Hi, I'm Andi. Check Models/ReconciliationModels.cs, then implement Services/InventoryReconciler.cs. Don't abort on bad lines: log them to `ParsingErrors`, process stock in order, and use LINQ for the summary.",
                FirstDraftSaved:
                    $"Saw your first save on {team.TicketId}. Make sure an `OUTBOUND` that would go negative logs an alert and leaves stock unchanged.",
                Paused:
                    $"Paused {team.TicketId}. Your code is saved until you're back.",
                Resumed:
                    $"Welcome back to {team.TicketId}. Pick up in `InventoryReconciler.cs` and run the tests.",
                CompileError:
                    "Build failed on {FirstDiagnostic}. Check the Problems tab and your types in `Models/ReconciliationModels.cs`.",
                TestsFailed:
                    "0/{TotalCount} tests passed on {TicketId}. Check how `TIMESTAMP|SKU|ACTION|QUANTITY` lines are split and validated.",
                TestsPartial:
                    "{PassedCount}/{TotalCount} tests passing on {TicketId}. Check the remaining failures (likely negative-stock `OUTBOUND` handling or LINQ sorting).",
                AllTestsPassedQa:
                    "All {TotalCount}/{TotalCount} inventory reconciliation tests passed.",
                AllTestsPassedLead:
                    $"Tests are green on {team.TicketId}. Open a pull request in the Workspace when you're ready for review.",
                ReplyOnTrack:
                [
                    $"Thanks for the update on {team.TicketId}.",
                    $"Noted. Ping us if you run into any issues."
                ],
                ReplyReadyPassed:
                    $"Awesome, I see the tests are green. Open your pull request for {team.TicketId} in the Workspace and I'll take a look.",
                ReplyReadyIncomplete:
                    $"Saw your Ready for Review update on {team.TicketId}, but some tests are still failing. Run `✓ Test` in the workspace first.",
                BlockedHints:
                [
                    new(["parse", "pipe", "split", "malformed", "parsingerror", "format", "timestamp"],
                        "Split each line by `'|'`, check for 4 parts, parse timestamp and positive int quantity with `TryParse`, and verify `ACTION` is `INBOUND`, `OUTBOUND`, or `ADJUSTMENT`. On failure, add to `ParsingErrors` and `continue`."),
                    new(["negative", "insufficient", "outbound", "stock", "alert", "sequential"],
                        "Process valid rows in order using a `Dictionary<string, int>`. If `ACTION == \"OUTBOUND\"` and `currentStock - qty < 0`, don't subtract; add an `InsufficientStockAlert` instead."),
                    new(["linq", "top", "3", "below", "10", "low", "summary", "projection"],
                        "Track outbound volume per SKU for valid outbounds, take top 3 with `.OrderByDescending(...).Take(3)`, and filter final stock `< 10` for low-stock SKUs.")
                ],
                BlockedFallbackHints:
                [
                    "Split the work into 3 steps: parse lines into `ParsingErrors`, update stock sequentially, then build the LINQ summary.",
                    "Make sure `OUTBOUND` doesn't mutate stock when `currentStock - qty < 0`.",
                    "Run `✓ Test` with 'Failed only' to see which section (Parsing, Reconciliation, or LINQ) is failing."
                ]),

            "SCEN-CS-003" => new ScenarioScriptProfile(
                ProjectManager: new(TeamFeedConstants.PersonaRoles.ProjectManager, "Andrea Lim", "Product Delivery Lead", "AL"),
                TechLead: new(TeamFeedConstants.PersonaRoles.TechLead, "Rafael Cruz", leadTitle, "RC"),
                QaTester: new(TeamFeedConstants.PersonaRoles.QaTester, "Trisha Gomez", "QA Release Engineer", "TG"),
                KickoffPm:
                    $"Hey, {team.TicketId} is blocking the payday sale. {team.SprintGoal} Post updates here as you work through the fixes.",
                KickoffLead:
                    $"Hi, I'm Rafael. Check CheckoutController.cs, CheckoutRequest.cs, and DiscountCacheService.cs. Look at DI lifetimes, `DeliveryNotes` nullability, and duplicate POSTs on refresh.",
                FirstDraftSaved:
                    $"Saw your first save on {team.TicketId}. Check `DiscountCacheService`: a singleton holding a scoped `DbContext` will throw at runtime.",
                Paused:
                    $"Paused {team.TicketId}. Your fixes are saved.",
                Resumed:
                    $"Welcome back to {team.TicketId}. Run the test suite to check DI, model binding, and PRG.",
                CompileError:
                    "Build failed on {FirstDiagnostic}. Check the Problems tab for the exact file and line.",
                TestsFailed:
                    "0/{TotalCount} tests passed on {TicketId}. Check DI lifetimes, `DeliveryNotes` nullability, and Post-Redirect-Get.",
                TestsPartial:
                    "{PassedCount}/{TotalCount} tests passing on {TicketId}. Check the Tests tab for the remaining failures.",
                AllTestsPassedQa:
                    "All {TotalCount}/{TotalCount} checkout tests passed.",
                AllTestsPassedLead:
                    $"All tests are green on {team.TicketId}. Open a pull request in the Workspace whenever you're ready for review.",
                ReplyOnTrack:
                [
                    $"Thanks for the {team.TicketId} update.",
                    $"Noted. Let us know if you hit any blockers."
                ],
                ReplyReadyPassed:
                    $"Great, all {team.TicketId} checkout tests look green. Open your pull request in the Workspace and I'll review your changes.",
                ReplyReadyIncomplete:
                    $"Saw your Ready for Review update on {team.TicketId}, but some tests aren't passing yet. Run `✓ Test` in the workspace first.",
                BlockedHints:
                [
                    new(["di", "singleton", "scoped", "captive", "dbcontext", "lifetime", "service", "scope"],
                        "A Singleton (`DiscountCacheService`) can't directly inject a Scoped `DbContext`. Use `IServiceScopeFactory` to create a scope per refresh, or register it as Scoped."),
                    new(["null", "nullable", "deliverynotes", "deliveryaddress", "model", "binding", "required"],
                        "In `CheckoutRequest.cs`, make `DeliveryNotes` nullable (`string?`) without `[Required]`, and keep `DeliveryAddress` `[Required]`."),
                    new(["prg", "redirect", "promo", "refresh", "stack", "duplicate", "idempoten"],
                        "Return `RedirectToAction(...)` after a valid checkout POST (PRG), and guard against applying the same promo code twice.")
                ],
                BlockedFallbackHints:
                [
                    "Check `DiscountCacheService.cs` for a Scoped dependency injected into a Singleton.",
                    "Check `CheckoutRequest.cs`: non-nullable `string` properties are treated as required by MVC model binding unless marked `string?`.",
                    "Check `CheckoutController.cs` POST: use `RedirectToAction` (PRG) and prevent duplicate promo-code application."
                ]),

            "SCEN-CS-004" => new ScenarioScriptProfile(
                ProjectManager: new(TeamFeedConstants.PersonaRoles.ProjectManager, "Miguel Soriano", "Engineering Program Manager", "MS"),
                TechLead: new(TeamFeedConstants.PersonaRoles.TechLead, "Dr. Hannah Aquino", leadTitle, "HA"),
                QaTester: new(TeamFeedConstants.PersonaRoles.QaTester, "Kevin Dela Rosa", "Performance & QA Engineer", "KD"),
                KickoffPm:
                    $"Hey, {team.TicketId} is our priority for the flash sale. {team.SprintGoal} Post updates here as you go.",
                KickoffLead:
                    $"Hi, I'm Hannah. Open ReservationModels.cs and ReservationsController.cs. Focus on quantity <= 4, a 3-attempt concurrency retry returning 409, 10-minute hold expiration, and `Idempotency-Key`.",
                FirstDraftSaved:
                    $"Saw your first save on {team.TicketId}. Pass `CancellationToken` through async calls and exclude expired (>10 min) `PendingPayment` holds when checking availability.",
                Paused:
                    $"Paused {team.TicketId}. Your draft is saved.",
                Resumed:
                    $"Welcome back to {team.TicketId}. Open `ReservationsController.cs` and run `✓ Test`.",
                CompileError:
                    "Build failed on {FirstDiagnostic}. Check `async Task<...>` return types and `Models/ReservationModels.cs` in the Problems tab.",
                TestsFailed:
                    "0/{TotalCount} tests passed on {TicketId}. Check quantity bounds (1..4), availability math, and retry handling.",
                TestsPartial:
                    "{PassedCount}/{TotalCount} tests passing on {TicketId}. Check the remaining failures (409 conflict, 10-min hold expiry, or `Idempotency-Key`).",
                AllTestsPassedQa:
                    "All {TotalCount}/{TotalCount} flash-sale concurrency and idempotency tests passed.",
                AllTestsPassedLead:
                    $"All tests are green on {team.TicketId}. Open a pull request in the Workspace when you're ready for code review.",
                ReplyOnTrack:
                [
                    $"Thanks for the update on {team.TicketId}.",
                    $"Noted. Ping Hannah with a Blocked update if you hit any concurrency issues."
                ],
                ReplyReadyPassed:
                    $"Got it, I see all {team.TicketId} tests passing. Open your pull request in the Workspace and I'll review it right away.",
                ReplyReadyIncomplete:
                    $"Saw your Ready for Review update on {team.TicketId}, but some tests are still failing. Run `✓ Test` in the workspace first.",
                BlockedHints:
                [
                    new(["quantity", "4", "cap", "max", "badrequest", "0"],
                        "Reject `Quantity <= 0 || Quantity > 4` with 400 BadRequest before querying or reserving."),
                    new(["concurrency", "retry", "409", "conflict", "attempt", "3", "dbupdate"],
                        "Loop up to 3 attempts on concurrency conflicts, reload available seats, and return `Conflict(...)` (409) if all 3 fail."),
                    new(["expire", "10", "hold", "pendingpayment", "minute", "availability"],
                        "A `PendingPayment` hold is active only if `CreatedAt > now - TimeSpan.FromMinutes(10)` (or `ExpiresAt > now`). Exclude older holds from availability."),
                    new(["idempoten", "header", "key", "duplicate", "replay"],
                        "Check for an existing reservation with the same `Idempotency-Key` before deducting inventory, and return the stored result if found.")
                ],
                BlockedFallbackHints:
                [
                    "Validate `Quantity` (1..4) and check `Idempotency-Key` before starting the 3-attempt retry loop.",
                    "Compute availability from confirmed reservations plus non-expired (<= 10 min) `PendingPayment` holds.",
                    "Return HTTP 409 Conflict cleanly if all 3 concurrency retries fail."
                ]),

            _ => new ScenarioScriptProfile(
                ProjectManager: new(TeamFeedConstants.PersonaRoles.ProjectManager, "Janice Marie Revilla", "Project Manager", "JM"),
                TechLead: new(TeamFeedConstants.PersonaRoles.TechLead, "Patty Ting", leadTitle, "PT"),
                QaTester: new(TeamFeedConstants.PersonaRoles.QaTester, "Miguel Ramos", "QA Automation Engineer", "MR"),
                KickoffPm:
                    $"Hey, {team.TicketId} is assigned to you for {company.Name}. {team.SprintGoal} Post updates here anytime.",
                KickoffLead:
                    $"Hi, I'm Patty ({leadTitle}) for {team.TicketId}. Check the starter files and Spec in the workspace, then save your first draft when ready.",
                FirstDraftSaved:
                    $"Saw your first save on {team.TicketId}. Run `✓ Test` when you want QA feedback.",
                Paused:
                    $"Paused {team.TicketId}. Your code is saved until you resume.",
                Resumed:
                    $"Welcome back to {team.TicketId}. Pick up from your saved draft in the workspace.",
                CompileError:
                    "Build failed on {FirstDiagnostic}. Check the Problems tab and re-run.",
                TestsFailed:
                    "0/{TotalCount} tests passed on {TicketId}. Check the failing assertions in the Tests tab.",
                TestsPartial:
                    "{PassedCount}/{TotalCount} tests passing on {TicketId}. Check the remaining cases in the Tests tab.",
                AllTestsPassedQa:
                    "All {TotalCount}/{TotalCount} unit tests passed for {TicketId}.",
                AllTestsPassedLead:
                    $"All tests are green on {team.TicketId}. Open a pull request in the Workspace when you're ready for review.",
                ReplyOnTrack:
                [
                    $"Thanks for the update on {team.TicketId}.",
                    $"Noted. Let us know if you hit any blockers."
                ],
                ReplyReadyPassed:
                    $"Thanks for the update! Go ahead and open your pull request for {team.TicketId} in the Workspace and I'll review your changes.",
                ReplyReadyIncomplete:
                    $"Saw your Ready for Review update on {team.TicketId}, but some tests aren't passing yet. Run `✓ Test` in the workspace first.",
                BlockedHints: [],
                BlockedFallbackHints:
                [
                    "Re-read the functional requirements and acceptance criteria in the Spec tab.",
                    "Run `✓ Test` and filter to 'Failed only' to compare expected vs. actual results.",
                    "Check edge cases (null inputs, boundary limits, and exception types) in your entry-point method."
                ])
        };
    }
}
