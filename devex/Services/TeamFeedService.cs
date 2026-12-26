using System.Text.Json;
using devex.Data;
using devex.Data.Entities;
using devex.Models;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace devex.Services;

/// <summary>
/// Manages team communication channels, learner status reports, unread tracking,
/// and milestone-gated scripted team event triggers.
/// </summary>
public sealed class TeamFeedService
{
    private const int MinSummaryLength = 10;
    private const int MaxSummaryLength = 1000;
    private const int MaxBlockersLength = 600;
    private static readonly TimeSpan ReportCooldown = TimeSpan.FromSeconds(10);

    private readonly AppDbContext _db;
    private readonly ILogger<TeamFeedService> _logger;

    public TeamFeedService(AppDbContext db, ILogger<TeamFeedService> logger)
    {
        _db = db;
        _logger = logger;
    }

    public async Task<int> GetUnreadCountAsync(Guid userId, CancellationToken ct = default)
    {
        var enrollments = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .Where(e => e.UserId == userId && e.Status != EnrollmentStatus.Dropped)
            .ToListAsync(ct);

        if (enrollments.Count == 0)
        {
            return 0;
        }

        await EnsureBackfilledForEnrollmentsAsync(userId, enrollments, ct);

        var activeEnrollmentIds = enrollments.Select(e => e.Id).ToList();
        return await _db.TeamFeedMessages
            .AsNoTracking()
            .CountAsync(m => m.UserId == userId && activeEnrollmentIds.Contains(m.EnrollmentId) && !m.IsRead, ct);
    }

    public async Task<int> GetChannelUnreadCountAsync(Guid userId, string scenarioCode, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scenarioCode))
        {
            return 0;
        }

        var normalized = scenarioCode.Trim().ToUpperInvariant();
        var enrollment = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.Status != EnrollmentStatus.Dropped
                     && e.Scenario != null
                     && e.Scenario.Code.ToUpper() == normalized,
                ct);

        if (enrollment is null)
        {
            return 0;
        }

        await EnsureBackfilledForEnrollmentsAsync(userId, [enrollment], ct);

        return await _db.TeamFeedMessages
            .AsNoTracking()
            .CountAsync(m => m.EnrollmentId == enrollment.Id && !m.IsRead, ct);
    }

    public async Task<TeamFeedHubResponse> GetDashboardHubAsync(
        Guid userId,
        string? selectedScenarioCode,
        string? personaFilter,
        bool unreadOnly,
        CancellationToken ct = default)
    {
        var enrollments = await LoadUserEnrollmentsAsync(userId, ct);
        var messages = await LoadMessagesForEnrollmentsAsync(userId, enrollments, ct);
        if (await EnsureBackfilledFromLoadedMessagesAsync(userId, enrollments, messages, ct))
        {
            messages = await LoadMessagesForEnrollmentsAsync(userId, enrollments, ct);
        }

        var (overview, channels) = BuildOverviewAndChannels(enrollments, messages);

        string? resolvedCode = null;
        if (channels.Count > 0)
        {
            if (!string.IsNullOrWhiteSpace(selectedScenarioCode))
            {
                var match = channels.FirstOrDefault(c =>
                    string.Equals(c.ScenarioCode, selectedScenarioCode.Trim(), StringComparison.OrdinalIgnoreCase));
                resolvedCode = match?.ScenarioCode;
            }

            resolvedCode ??= channels[0].ScenarioCode;
        }

        var selectedChannel = resolvedCode is null
            ? null
            : channels.FirstOrDefault(c => string.Equals(c.ScenarioCode, resolvedCode, StringComparison.OrdinalIgnoreCase));

        var filteredMessages = selectedChannel is null
            ? []
            : FilterAndMapMessages(
                messages.Where(m => m.EnrollmentId == selectedChannel.EnrollmentId),
                personaFilter,
                unreadOnly);

        return new TeamFeedHubResponse(overview, channels, resolvedCode, filteredMessages);
    }

    public async Task<TeamFeedChannelDetailResponse?> GetChannelFeedAsync(
        Guid userId,
        string scenarioCode,
        string? personaFilter,
        bool unreadOnly,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scenarioCode))
        {
            return null;
        }

        var enrollments = await LoadUserEnrollmentsAsync(userId, ct);

        var normalized = scenarioCode.Trim().ToUpperInvariant();
        var target = enrollments.FirstOrDefault(e =>
            e.Scenario is not null && e.Scenario.Code.ToUpperInvariant() == normalized);

        if (target is null)
        {
            return null;
        }

        var messages = await LoadMessagesForEnrollmentsAsync(userId, enrollments, ct);
        if (await EnsureBackfilledFromLoadedMessagesAsync(userId, enrollments, messages, ct))
        {
            messages = await LoadMessagesForEnrollmentsAsync(userId, enrollments, ct);
        }

        var (overview, channels) = BuildOverviewAndChannels(enrollments, messages);
        var channel = channels.First(c => c.EnrollmentId == target.Id);
        var filteredMessages = FilterAndMapMessages(
            messages.Where(m => m.EnrollmentId == target.Id),
            personaFilter,
            unreadOnly);

        return new TeamFeedChannelDetailResponse(channel, filteredMessages, overview);
    }

    public async Task<TeamFeedActionResult<MarkChannelReadResponse>> MarkChannelReadAsync(
        Guid userId,
        string scenarioCode,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scenarioCode))
        {
            return new TeamFeedActionResult<MarkChannelReadResponse>(false, StatusCodes.Status400BadRequest, "Scenario code is required.");
        }

        var normalized = scenarioCode.Trim().ToUpperInvariant();
        var enrollment = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.Status != EnrollmentStatus.Dropped
                     && e.Scenario != null
                     && e.Scenario.Code.ToUpper() == normalized,
                ct);

        if (enrollment is null)
        {
            return new TeamFeedActionResult<MarkChannelReadResponse>(false, StatusCodes.Status404NotFound, "Team channel not found.");
        }

        var markedCount = await _db.TeamFeedMessages
            .Where(m => m.UserId == userId && m.EnrollmentId == enrollment.Id && !m.IsRead)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.IsRead, true)
                .SetProperty(m => m.UpdatedAt, DateTimeOffset.UtcNow), ct);

        var activeEnrollmentIds = await _db.SimulationEnrollments
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.Status != EnrollmentStatus.Dropped)
            .Select(e => e.Id)
            .ToListAsync(ct);

        var totalUnread = await _db.TeamFeedMessages
            .AsNoTracking()
            .CountAsync(m => m.UserId == userId && activeEnrollmentIds.Contains(m.EnrollmentId) && !m.IsRead, ct);

        return new TeamFeedActionResult<MarkChannelReadResponse>(
            true,
            StatusCodes.Status200OK,
            Data: new MarkChannelReadResponse(markedCount, 0, totalUnread));
    }

    public async Task<TeamFeedActionResult<PostStatusReportResponse>> PostStatusReportAsync(
        Guid userId,
        string authorDisplayName,
        string scenarioCode,
        CreateStatusReportRequest? request,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scenarioCode))
        {
            return new TeamFeedActionResult<PostStatusReportResponse>(false, StatusCodes.Status400BadRequest, "Scenario code is required.");
        }

        var normalizedCode = scenarioCode.Trim().ToUpperInvariant();
        var enrollment = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.Status != EnrollmentStatus.Dropped
                     && e.Scenario != null
                     && e.Scenario.Code.ToUpper() == normalizedCode,
                ct);

        if (enrollment is null || enrollment.Scenario is null)
        {
            return new TeamFeedActionResult<PostStatusReportResponse>(false, StatusCodes.Status404NotFound, "Team channel not found.");
        }

        if (enrollment.Status == EnrollmentStatus.Completed)
        {
            return new TeamFeedActionResult<PostStatusReportResponse>(
                false,
                StatusCodes.Status409Conflict,
                "This simulation is completed, so its team channel is read-only.");
        }

        var fieldErrors = new Dictionary<string, string[]>(StringComparer.Ordinal);
        var badge = request?.StatusBadge?.Trim().ToLowerInvariant() ?? string.Empty;
        if (badge is not (TeamFeedConstants.StatusBadges.OnTrack or TeamFeedConstants.StatusBadges.Blocked or TeamFeedConstants.StatusBadges.ReadyForReview))
        {
            fieldErrors["statusBadge"] = ["Select On Track, Blocked, or Ready for Review."];
        }

        var summary = request?.Summary?.Trim() ?? string.Empty;
        if (summary.Length < MinSummaryLength)
        {
            fieldErrors["summary"] = [$"Status summary must be at least {MinSummaryLength} characters."];
        }
        else if (summary.Length > MaxSummaryLength)
        {
            fieldErrors["summary"] = [$"Status summary cannot exceed {MaxSummaryLength} characters."];
        }

        var blockers = string.IsNullOrWhiteSpace(request?.Blockers) ? null : request!.Blockers!.Trim();
        if (blockers is not null && blockers.Length > MaxBlockersLength)
        {
            fieldErrors["blockers"] = [$"Blockers note cannot exceed {MaxBlockersLength} characters."];
        }

        if (fieldErrors.Count > 0)
        {
            return new TeamFeedActionResult<PostStatusReportResponse>(
                false,
                StatusCodes.Status400BadRequest,
                "Please fix the highlighted fields.",
                fieldErrors);
        }

        var now = DateTimeOffset.UtcNow;
        var latestReportAt = await _db.TeamFeedMessages
            .AsNoTracking()
            .Where(m => m.EnrollmentId == enrollment.Id && m.MessageKind == TeamFeedConstants.MessageKinds.StatusReport)
            .OrderByDescending(m => m.CreatedAt)
            .Select(m => (DateTimeOffset?)m.CreatedAt)
            .FirstOrDefaultAsync(ct);

        if (latestReportAt.HasValue && (now - latestReportAt.Value) < ReportCooldown)
        {
            var waitSeconds = Math.Max(1, (int)Math.Ceiling((ReportCooldown - (now - latestReportAt.Value)).TotalSeconds));
            return new TeamFeedActionResult<PostStatusReportResponse>(
                false,
                StatusCodes.Status429TooManyRequests,
                $"Please wait {waitSeconds}s before posting another status report.");
        }

        var (company, team) = ParseContexts(enrollment.Scenario);
        var reportEntity = new TeamFeedMessageEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ScenarioId = enrollment.ScenarioId,
            EnrollmentId = enrollment.Id,
            MessageKind = TeamFeedConstants.MessageKinds.StatusReport,
            PersonaRole = TeamFeedConstants.PersonaRoles.Learner,
            AuthorName = string.IsNullOrWhiteSpace(authorDisplayName) ? "Junior Developer" : authorDisplayName.Trim(),
            AuthorTitle = "Junior C# Developer",
            TriggerType = null,
            DedupeKey = null,
            StatusBadge = badge,
            Body = summary,
            Blockers = blockers,
            MetadataJson = JsonSerializer.Serialize(new { ticketId = team.TicketId }),
            IsRead = true,
            CreatedAt = now,
            UpdatedAt = now
        };

        _db.TeamFeedMessages.Add(reportEntity);
        await _db.SaveChangesAsync(ct);

        var replyEntity = await GenerateStatusReportReplyAsync(
            enrollment,
            enrollment.Scenario,
            company,
            team,
            reportEntity,
            ct);

        var enrollments = await LoadUserEnrollmentsAsync(userId, ct);
        var messages = await LoadMessagesForEnrollmentsAsync(userId, enrollments, ct);
        var (overview, channels) = BuildOverviewAndChannels(enrollments, messages);
        var updatedChannel = channels.First(c => c.EnrollmentId == enrollment.Id);

        return new TeamFeedActionResult<PostStatusReportResponse>(
            true,
            StatusCodes.Status201Created,
            Data: new PostStatusReportResponse(
                "Status report posted to team feed.",
                MapMessage(reportEntity),
                replyEntity is null ? null : MapMessage(replyEntity),
                updatedChannel,
                overview));
    }

    public async Task ClearMessagesForReenrollmentAsync(Guid enrollmentId, CancellationToken ct = default)
    {
        try
        {
            await _db.TeamFeedMessages
                .Where(m => m.EnrollmentId == enrollmentId)
                .ExecuteDeleteAsync(ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to clear prior team feed messages for enrollment {EnrollmentId}.", enrollmentId);
        }
    }

    public async Task<TeamUpdateNotificationDto?> TryTriggerEnrolledAsync(
        Guid userId,
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        bool clearPriorRun,
        CancellationToken ct = default)
    {
        try
        {
            if (clearPriorRun)
            {
                await ClearMessagesForReenrollmentAsync(enrollment.Id, ct);
            }

            var (company, team) = ParseContexts(scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(scenario, team, company);
            var metaJson = JsonSerializer.Serialize(new { ticketId = team.TicketId });

            var inserted = new List<TeamFeedMessageEntity>();
            var pmMsg = await TryInsertMessageAsync(
                userId, scenario.Id, enrollment.Id,
                profile.ProjectManager,
                triggerType: "enrollment_kickoff",
                dedupeKey: "kickoff:pm",
                body: TeamEventScriptCatalog.Interpolate(profile.KickoffPm, scenario, team, company),
                metadataJson: metaJson,
                createdAt: enrollment.StartedAt,
                ct);
            if (pmMsg is not null) inserted.Add(pmMsg);

            var leadMsg = await TryInsertMessageAsync(
                userId, scenario.Id, enrollment.Id,
                profile.TechLead,
                triggerType: "enrollment_kickoff",
                dedupeKey: "kickoff:lead",
                body: TeamEventScriptCatalog.Interpolate(profile.KickoffLead, scenario, team, company),
                metadataJson: metaJson,
                createdAt: enrollment.StartedAt.AddSeconds(15),
                ct);
            if (leadMsg is not null) inserted.Add(leadMsg);

            for (var i = 0; i < profile.ExtraPersonas.Count; i++)
            {
                var cp = profile.ExtraPersonas[i];
                if (string.IsNullOrWhiteSpace(cp.KickoffMessage)) continue;
                var cpMsg = await TryInsertMessageAsync(
                    userId, scenario.Id, enrollment.Id,
                    cp.Persona,
                    triggerType: "enrollment_kickoff",
                    dedupeKey: $"kickoff:custom:{cp.Id}",
                    body: TeamEventScriptCatalog.Interpolate(cp.KickoffMessage, scenario, team, company),
                    metadataJson: metaJson,
                    createdAt: enrollment.StartedAt.AddSeconds(25 + (i * 5)),
                    ct);
                if (cpMsg is not null) inserted.Add(cpMsg);
            }

            return BuildNotification(scenario.Code, inserted);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to trigger enrollment kickoff messages for user {UserId}, scenario {ScenarioCode}.", userId, scenario.Code);
            return null;
        }
    }

    public async Task<TeamUpdateNotificationDto?> TryTriggerPausedAsync(
        Guid userId,
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        CancellationToken ct = default)
    {
        try
        {
            var (company, team) = ParseContexts(scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(scenario, team, company);
            var msg = await TryInsertMessageAsync(
                userId, scenario.Id, enrollment.Id,
                profile.ProjectManager,
                triggerType: "enrollment_paused",
                dedupeKey: $"paused:{enrollment.PauseCount}",
                body: TeamEventScriptCatalog.Interpolate(profile.Paused, scenario, team, company),
                metadataJson: JsonSerializer.Serialize(new { ticketId = team.TicketId, pauseCount = enrollment.PauseCount }),
                createdAt: DateTimeOffset.UtcNow,
                ct);

            return msg is null ? null : BuildNotification(scenario.Code, [msg]);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to trigger pause message for user {UserId}, scenario {ScenarioCode}.", userId, scenario.Code);
            return null;
        }
    }

    public async Task<TeamUpdateNotificationDto?> ResumeIfPausedAsync(
        SimulationEnrollmentEntity? enrollment,
        CancellationToken ct = default)
    {
        if (enrollment is null || enrollment.Status != EnrollmentStatus.Paused)
        {
            return null;
        }

        var now = DateTimeOffset.UtcNow;
        enrollment.Status = EnrollmentStatus.Active;
        enrollment.ResumedAt = now;
        enrollment.PausedAt = null;
        enrollment.UpdatedAt = now;
        await _db.SaveChangesAsync(ct);

        var scenario = enrollment.Scenario
            ?? await _db.Scenarios.AsNoTracking().FirstOrDefaultAsync(s => s.Id == enrollment.ScenarioId, ct);

        if (scenario is null)
        {
            return null;
        }

        return await TryTriggerResumedAsync(enrollment.UserId, enrollment, scenario, ct);
    }

    public async Task<TeamUpdateNotificationDto?> TryTriggerResumedForScenarioAsync(
        Guid userId,
        string scenarioIdOrCode,
        CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(scenarioIdOrCode))
        {
            return null;
        }

        var trimmed = scenarioIdOrCode.Trim();
        var isGuid = Guid.TryParse(trimmed, out var scenarioGuid);
        var upperCode = trimmed.ToUpperInvariant();

        var enrollment = await _db.SimulationEnrollments
            .AsNoTracking()
            .Include(e => e.Scenario)
            .FirstOrDefaultAsync(
                e => e.UserId == userId
                     && e.Status == EnrollmentStatus.Active
                     && e.Scenario != null
                     && (isGuid ? e.ScenarioId == scenarioGuid : e.Scenario.Code.ToUpper() == upperCode),
                ct);

        if (enrollment?.Scenario is null)
        {
            return null;
        }

        return await TryTriggerResumedAsync(userId, enrollment, enrollment.Scenario, ct);
    }

    public async Task<TeamUpdateNotificationDto?> TryTriggerResumedAsync(
        Guid userId,
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        CancellationToken ct = default)
    {
        try
        {
            var (company, team) = ParseContexts(scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(scenario, team, company);
            var msg = await TryInsertMessageAsync(
                userId, scenario.Id, enrollment.Id,
                profile.TechLead,
                triggerType: "enrollment_resumed",
                dedupeKey: $"resumed:{enrollment.PauseCount}",
                body: TeamEventScriptCatalog.Interpolate(profile.Resumed, scenario, team, company),
                metadataJson: JsonSerializer.Serialize(new { ticketId = team.TicketId, pauseCount = enrollment.PauseCount }),
                createdAt: DateTimeOffset.UtcNow,
                ct);

            return msg is null ? null : BuildNotification(scenario.Code, [msg]);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to trigger resume message for user {UserId}, scenario {ScenarioCode}.", userId, scenario.Code);
            return null;
        }
    }

    public async Task<TeamUpdateNotificationDto?> TryTriggerDraftSavedAsync(
        Guid userId,
        Guid scenarioId,
        CancellationToken ct = default)
    {
        try
        {
            var enrollment = await _db.SimulationEnrollments
                .AsNoTracking()
                .Include(e => e.Scenario)
                .FirstOrDefaultAsync(
                    e => e.UserId == userId
                         && e.ScenarioId == scenarioId
                         && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Paused),
                    ct);

            if (enrollment?.Scenario is null)
            {
                return null;
            }

            var (company, team) = ParseContexts(enrollment.Scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(enrollment.Scenario, team, company);

            var msg = await TryInsertMessageAsync(
                userId, enrollment.ScenarioId, enrollment.Id,
                profile.TechLead,
                triggerType: "first_draft_saved",
                dedupeKey: "first_draft_saved",
                body: TeamEventScriptCatalog.Interpolate(profile.FirstDraftSaved, enrollment.Scenario, team, company),
                metadataJson: JsonSerializer.Serialize(new { ticketId = team.TicketId }),
                createdAt: DateTimeOffset.UtcNow,
                ct);

            if (msg is not null)
            {
                await SimulationTaskService.AdvanceTeammateTicketsForStageAsync(_db, enrollment.Id, "first_draft_saved", ct);
            }

            return msg is null ? null : BuildNotification(enrollment.Scenario.Code, [msg]);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to trigger draft-saved message for user {UserId}, scenario {ScenarioId}.", userId, scenarioId);
            return null;
        }
    }

    public async Task<TeamUpdateNotificationDto?> TryTriggerCodeRunResultAsync(
        Guid userId,
        ScenarioDetailDto scenarioDto,
        CodeRunResponse result,
        CancellationToken ct = default)
    {
        if (result.Compiled)
        {
            return null;
        }

        try
        {
            var enrollment = await _db.SimulationEnrollments
                .AsNoTracking()
                .Include(e => e.Scenario)
                .FirstOrDefaultAsync(
                    e => e.UserId == userId
                         && e.ScenarioId == scenarioDto.Id
                         && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Paused),
                    ct);

            if (enrollment?.Scenario is null)
            {
                return null;
            }

            return await TryInsertCompileErrorAsync(userId, enrollment, enrollment.Scenario, result.Diagnostics, ct);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to trigger code-run message for user {UserId}, scenario {ScenarioCode}.", userId, scenarioDto.Code);
            return null;
        }
    }

    public async Task<TeamUpdateNotificationDto?> TryTriggerTestRunResultAsync(
        Guid userId,
        ScenarioDetailDto scenarioDto,
        TestRunResponse result,
        CancellationToken ct = default)
    {
        try
        {
            var enrollment = await _db.SimulationEnrollments
                .AsNoTracking()
                .Include(e => e.Scenario)
                .FirstOrDefaultAsync(
                    e => e.UserId == userId
                         && e.ScenarioId == scenarioDto.Id
                         && (e.Status == EnrollmentStatus.Active || e.Status == EnrollmentStatus.Paused),
                    ct);

            if (enrollment?.Scenario is null)
            {
                return null;
            }

            if (!result.Compiled)
            {
                return await TryInsertCompileErrorAsync(userId, enrollment, enrollment.Scenario, result.Diagnostics, ct);
            }

            if (result.TimedOut || result.MemoryExceeded || result.TotalCount <= 0)
            {
                return null;
            }

            var scenario = enrollment.Scenario;
            var (company, team) = ParseContexts(scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(scenario, team, company);
            var metaJson = JsonSerializer.Serialize(new
            {
                ticketId = team.TicketId,
                passedTests = result.PassedCount,
                totalTests = result.TotalCount
            });

            if (result.PassedCount == 0)
            {
                var failedMsg = await TryInsertMessageAsync(
                    userId, scenario.Id, enrollment.Id,
                    profile.QaTester,
                    triggerType: "tests_failed",
                    dedupeKey: "tests_failed:0",
                    body: TeamEventScriptCatalog.Interpolate(
                        profile.TestsFailed, scenario, team, company, result.PassedCount, result.TotalCount),
                    metadataJson: metaJson,
                    createdAt: DateTimeOffset.UtcNow,
                    ct);

                return failedMsg is null ? null : BuildNotification(scenario.Code, [failedMsg]);
            }

            if (result.PassedCount < result.TotalCount)
            {
                // High-water mark gating: only unlock a new QA progress note when passedCount strictly exceeds prior high-water mark.
                var existingKeys = await _db.TeamFeedMessages
                    .AsNoTracking()
                    .Where(m => m.EnrollmentId == enrollment.Id
                                && m.DedupeKey != null
                                && (m.DedupeKey.StartsWith("tests_partial:hwm:") || m.DedupeKey == "all_tests_passed:qa"))
                    .Select(m => m.DedupeKey!)
                    .ToListAsync(ct);

                if (existingKeys.Contains("all_tests_passed:qa", StringComparer.Ordinal))
                {
                    return null;
                }

                var maxPassed = ParseMaxPassedFromKeys(existingKeys);
                if (result.PassedCount <= maxPassed)
                {
                    return null;
                }

                var partialMsg = await TryInsertMessageAsync(
                    userId, scenario.Id, enrollment.Id,
                    profile.QaTester,
                    triggerType: "tests_partial",
                    dedupeKey: $"tests_partial:hwm:{result.PassedCount}",
                    body: TeamEventScriptCatalog.Interpolate(
                        profile.TestsPartial, scenario, team, company, result.PassedCount, result.TotalCount),
                    metadataJson: metaJson,
                    createdAt: DateTimeOffset.UtcNow,
                    ct);

                return partialMsg is null ? null : BuildNotification(scenario.Code, [partialMsg]);
            }

            var inserted = new List<TeamFeedMessageEntity>();
            var now = DateTimeOffset.UtcNow;

            var qaPassMsg = await TryInsertMessageAsync(
                userId, scenario.Id, enrollment.Id,
                profile.QaTester,
                triggerType: "all_tests_passed",
                dedupeKey: "all_tests_passed:qa",
                body: TeamEventScriptCatalog.Interpolate(
                    profile.AllTestsPassedQa, scenario, team, company, result.PassedCount, result.TotalCount),
                metadataJson: metaJson,
                createdAt: now,
                ct);
            if (qaPassMsg is not null) inserted.Add(qaPassMsg);

            var leadPassMsg = await TryInsertMessageAsync(
                userId, scenario.Id, enrollment.Id,
                profile.TechLead,
                triggerType: "all_tests_passed",
                dedupeKey: "all_tests_passed:lead",
                body: TeamEventScriptCatalog.Interpolate(
                    profile.AllTestsPassedLead, scenario, team, company, result.PassedCount, result.TotalCount),
                metadataJson: metaJson,
                createdAt: now.AddSeconds(2),
                ct);
            if (leadPassMsg is not null) inserted.Add(leadPassMsg);

            await SimulationTaskService.AdvanceTeammateTicketsForStageAsync(_db, enrollment.Id, "all_tests_passed", ct);

            return BuildNotification(scenario.Code, inserted);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to trigger test-run message for user {UserId}, scenario {ScenarioCode}.", userId, scenarioDto.Code);
            return null;
        }
    }

    public async Task<TeamUpdateNotificationDto?> TryTriggerPullRequestReviewAsync(
        Guid userId,
        ScenarioEntity scenario,
        Guid pullRequestId,
        int prNumber,
        int pushCount,
        bool approved,
        int passedTests,
        int totalTests,
        bool isNewPr,
        CancellationToken ct = default)
    {
        try
        {
            var enrollment = await _db.SimulationEnrollments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    e => e.UserId == userId
                         && e.ScenarioId == scenario.Id
                         && e.Status != EnrollmentStatus.Dropped,
                    ct);

            if (enrollment is null)
            {
                return null;
            }

            var (company, team) = ParseContexts(scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(scenario, team, company);
            var action = isNewPr ? $"opened PR #{prNumber}" : $"pushed update #{pushCount} to PR #{prNumber}";
            var body = approved
                ? $"Approved after you {action} on {team.TicketId} ({passedTests}/{totalTests} tests passing). Ready to merge."
                : $"Requested changes after you {action} on {team.TicketId} ({passedTests}/{totalTests} tests passing). Check the PR tab for details.";

            var msg = await TryInsertMessageAsync(
                userId,
                scenario.Id,
                enrollment.Id,
                profile.TechLead,
                triggerType: approved ? "pr_approved" : "pr_changes_requested",
                dedupeKey: $"pr:{pullRequestId}:push:{pushCount}",
                body: body,
                metadataJson: JsonSerializer.Serialize(new { ticketId = team.TicketId, prNumber, pushCount, approved }),
                createdAt: DateTimeOffset.UtcNow,
                ct);

            return msg is null ? null : BuildNotification(scenario.Code, [msg]);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to trigger PR review message for user {UserId}, scenario {ScenarioCode}.", userId, scenario.Code);
            return null;
        }
    }

    public async Task<TeamUpdateNotificationDto?> TryTriggerPullRequestMergedAsync(
        Guid userId,
        ScenarioEntity scenario,
        Guid pullRequestId,
        int prNumber,
        string targetBranch,
        CancellationToken ct = default)
    {
        try
        {
            var enrollment = await _db.SimulationEnrollments
                .AsNoTracking()
                .FirstOrDefaultAsync(
                    e => e.UserId == userId
                         && e.ScenarioId == scenario.Id
                         && e.Status != EnrollmentStatus.Dropped,
                    ct);

            if (enrollment is null)
            {
                return null;
            }

            var (company, team) = ParseContexts(scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(scenario, team, company);
            var msg = await TryInsertMessageAsync(
                userId,
                scenario.Id,
                enrollment.Id,
                profile.ProjectManager,
                triggerType: "pr_merged",
                dedupeKey: $"pr:{pullRequestId}:merged",
                body: $"PR #{prNumber} merged into `{targetBranch}`. {team.TicketId} is complete — +{scenario.XpReward} XP awarded!",
                metadataJson: JsonSerializer.Serialize(new { ticketId = team.TicketId, prNumber, xpReward = scenario.XpReward }),
                createdAt: DateTimeOffset.UtcNow,
                ct);

            if (msg is not null)
            {
                await SimulationTaskService.AdvanceTeammateTicketsForStageAsync(_db, enrollment.Id, "pr_merged", ct);
            }

            return msg is null ? null : BuildNotification(scenario.Code, [msg]);
        }
        catch (Exception ex)
        {
            _logger.LogWarning(ex, "Failed to trigger PR merged message for user {UserId}, scenario {ScenarioCode}.", userId, scenario.Code);
            return null;
        }
    }

    private async Task<TeamUpdateNotificationDto?> TryInsertCompileErrorAsync(
        Guid userId,
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        IReadOnlyList<CompilerDiagnosticDto> diagnostics,
        CancellationToken ct)
    {
        var (company, team) = ParseContexts(scenario);
        var profile = TeamEventScriptCatalog.ResolveProfile(scenario, team, company);
        var firstDiag = diagnostics.FirstOrDefault(d => string.Equals(d.Severity, "error", StringComparison.OrdinalIgnoreCase))
                        ?? diagnostics.FirstOrDefault();

        var diagLabel = firstDiag is null
            ? "a C# compiler error"
            : $"{firstDiag.Code} in {firstDiag.File} (line {firstDiag.Line})";

        var metaJson = JsonSerializer.Serialize(new
        {
            ticketId = team.TicketId,
            diagnosticCode = firstDiag?.Code,
            diagnosticFile = firstDiag?.File,
            diagnosticLine = firstDiag?.Line
        });

        var msg = await TryInsertMessageAsync(
            userId, scenario.Id, enrollment.Id,
            profile.TechLead,
            triggerType: "tests_compile_error",
            dedupeKey: "tests_compile_error",
            body: TeamEventScriptCatalog.Interpolate(
                profile.CompileError, scenario, team, company, firstDiagnostic: diagLabel),
            metadataJson: metaJson,
            createdAt: DateTimeOffset.UtcNow,
            ct);

        return msg is null ? null : BuildNotification(scenario.Code, [msg]);
    }

    private async Task<TeamFeedMessageEntity?> GenerateStatusReportReplyAsync(
        SimulationEnrollmentEntity enrollment,
        ScenarioEntity scenario,
        ScenarioCompanyContextDto company,
        ScenarioTeamContextDto team,
        TeamFeedMessageEntity report,
        CancellationToken ct)
    {
        var profile = TeamEventScriptCatalog.ResolveProfile(scenario, team, company);
        var now = report.CreatedAt.AddSeconds(1);

        TeamPersonaDto responder;
        string replyBody;

        switch (report.StatusBadge)
        {
            case TeamFeedConstants.StatusBadges.Blocked:
                var priorBlocked = await _db.TeamFeedMessages
                    .AsNoTracking()
                    .CountAsync(
                        m => m.EnrollmentId == enrollment.Id
                             && m.Id != report.Id
                             && m.MessageKind == TeamFeedConstants.MessageKinds.StatusReport
                             && m.StatusBadge == TeamFeedConstants.StatusBadges.Blocked,
                        ct);

                var (blockedResponder, matchedReply) = TeamEventScriptCatalog.MatchBlockedReplyWithSpeaker(
                    profile, report.Body, report.Blockers, priorBlocked);
                responder = blockedResponder;
                replyBody = matchedReply
                            ?? "Let's look through the failing test assertions in the Workspace together—check the Spec acceptance criteria for any boundary cases.";
                break;

            case TeamFeedConstants.StatusBadges.ReadyForReview:
                var hasAllPassed = await _db.TeamFeedMessages
                    .AsNoTracking()
                    .AnyAsync(m => m.EnrollmentId == enrollment.Id && m.DedupeKey == "all_tests_passed:qa", ct);

                if (hasAllPassed)
                {
                    responder = profile.TechLead;
                    replyBody = TeamEventScriptCatalog.Interpolate(profile.ReplyReadyPassed, scenario, team, company);
                }
                else
                {
                    responder = profile.QaTester;
                    var partialKeys = await _db.TeamFeedMessages
                        .AsNoTracking()
                        .Where(m => m.EnrollmentId == enrollment.Id
                                    && m.DedupeKey != null
                                    && m.DedupeKey.StartsWith("tests_partial:hwm:"))
                        .Select(m => m.DedupeKey!)
                        .ToListAsync(ct);

                    var maxPassed = ParseMaxPassedFromKeys(partialKeys);
                    replyBody = TeamEventScriptCatalog.Interpolate(profile.ReplyReadyIncomplete, scenario, team, company);
                    if (maxPassed > 0)
                    {
                        replyBody += $" (Latest recorded progress: {maxPassed} test case(s) passing so far.)";
                    }
                }
                break;

            default:
                responder = profile.ProjectManager;
                var priorOnTrack = await _db.TeamFeedMessages
                    .AsNoTracking()
                    .CountAsync(
                        m => m.EnrollmentId == enrollment.Id
                             && m.Id != report.Id
                             && m.MessageKind == TeamFeedConstants.MessageKinds.StatusReport
                             && m.StatusBadge == TeamFeedConstants.StatusBadges.OnTrack,
                        ct);

                var template = profile.ReplyOnTrack[Math.Abs(priorOnTrack) % profile.ReplyOnTrack.Count];
                replyBody = TeamEventScriptCatalog.Interpolate(template, scenario, team, company);
                break;
        }

        return await TryInsertMessageAsync(
            report.UserId,
            scenario.Id,
            enrollment.Id,
            responder,
            triggerType: "status_report_reply",
            dedupeKey: $"reply:{report.Id}",
            body: replyBody,
            metadataJson: JsonSerializer.Serialize(new
            {
                ticketId = team.TicketId,
                replyToId = report.Id,
                replyToStatus = report.StatusBadge
            }),
            createdAt: now,
            ct);
    }

    private async Task<bool> EnsureBackfilledFromLoadedMessagesAsync(
        Guid userId,
        IReadOnlyList<SimulationEnrollmentEntity> enrollments,
        IReadOnlyList<TeamFeedMessageEntity> loadedMessages,
        CancellationToken ct)
    {
        if (enrollments.Count == 0)
        {
            return false;
        }

        var keyLookup = loadedMessages
            .Where(m => m.DedupeKey is not null)
            .GroupBy(m => m.EnrollmentId)
            .ToDictionary(g => g.Key, g => g.Select(m => m.DedupeKey!).ToHashSet(StringComparer.Ordinal));

        var missingKickoff = false;
        var missingFirstDraftScenarioIds = new List<Guid>();

        foreach (var enrollment in enrollments)
        {
            if (enrollment.Scenario is null) continue;
            keyLookup.TryGetValue(enrollment.Id, out var keys);
            if (keys is null || !keys.Contains("kickoff:pm") || !keys.Contains("kickoff:lead"))
            {
                missingKickoff = true;
            }
            if (keys is null || !keys.Contains("first_draft_saved"))
            {
                missingFirstDraftScenarioIds.Add(enrollment.ScenarioId);
            }
        }

        Dictionary<Guid, DateTimeOffset> draftDatesByScenario = [];
        if (missingFirstDraftScenarioIds.Count > 0)
        {
            draftDatesByScenario = await _db.WorkspaceCodeDrafts
                .AsNoTracking()
                .Where(d => d.UserId == userId && missingFirstDraftScenarioIds.Contains(d.ScenarioId))
                .GroupBy(d => d.ScenarioId)
                .Select(g => new { ScenarioId = g.Key, EarliestAt = g.Min(d => d.CreatedAt) })
                .ToDictionaryAsync(x => x.ScenarioId, x => x.EarliestAt, ct);
        }

        if (!missingKickoff && draftDatesByScenario.Count == 0)
        {
            // Fast path: check if any custom persona kickoff is missing (in-memory only).
            var missingCustom = false;
            foreach (var enrollment in enrollments)
            {
                if (enrollment.Scenario is null) continue;
                var (company, team) = ParseContexts(enrollment.Scenario);
                var profile = TeamEventScriptCatalog.ResolveProfile(enrollment.Scenario, team, company);
                if (profile.ExtraPersonas.Count == 0) continue;
                keyLookup.TryGetValue(enrollment.Id, out var keys);
                if (profile.ExtraPersonas.Any(cp => !string.IsNullOrWhiteSpace(cp.KickoffMessage) && (keys is null || !keys.Contains($"kickoff:custom:{cp.Id}"))))
                {
                    missingCustom = true;
                    break;
                }
            }

            if (!missingCustom)
            {
                return false;
            }
        }

        var insertedAny = false;
        foreach (var enrollment in enrollments)
        {
            if (enrollment.Scenario is null) continue;

            keyLookup.TryGetValue(enrollment.Id, out var keys);
            keys ??= new HashSet<string>(StringComparer.Ordinal);

            var (company, team) = ParseContexts(enrollment.Scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(enrollment.Scenario, team, company);
            var metaJson = JsonSerializer.Serialize(new { ticketId = team.TicketId });

            if (!keys.Contains("kickoff:pm"))
            {
                var inserted = await TryInsertMessageAsync(
                    userId, enrollment.ScenarioId, enrollment.Id,
                    profile.ProjectManager,
                    triggerType: "enrollment_kickoff",
                    dedupeKey: "kickoff:pm",
                    body: TeamEventScriptCatalog.Interpolate(profile.KickoffPm, enrollment.Scenario, team, company),
                    metadataJson: metaJson,
                    createdAt: enrollment.StartedAt,
                    ct);
                if (inserted is not null) insertedAny = true;
            }

            if (!keys.Contains("kickoff:lead"))
            {
                var inserted = await TryInsertMessageAsync(
                    userId, enrollment.ScenarioId, enrollment.Id,
                    profile.TechLead,
                    triggerType: "enrollment_kickoff",
                    dedupeKey: "kickoff:lead",
                    body: TeamEventScriptCatalog.Interpolate(profile.KickoffLead, enrollment.Scenario, team, company),
                    metadataJson: metaJson,
                    createdAt: enrollment.StartedAt.AddSeconds(15),
                    ct);
                if (inserted is not null) insertedAny = true;
            }

            for (var i = 0; i < profile.ExtraPersonas.Count; i++)
            {
                var cp = profile.ExtraPersonas[i];
                if (string.IsNullOrWhiteSpace(cp.KickoffMessage)) continue;
                var key = $"kickoff:custom:{cp.Id}";
                if (keys.Contains(key)) continue;

                var inserted = await TryInsertMessageAsync(
                    userId, enrollment.ScenarioId, enrollment.Id,
                    cp.Persona,
                    triggerType: "enrollment_kickoff",
                    dedupeKey: key,
                    body: TeamEventScriptCatalog.Interpolate(cp.KickoffMessage, enrollment.Scenario, team, company),
                    metadataJson: metaJson,
                    createdAt: enrollment.StartedAt.AddSeconds(25 + (i * 5)),
                    ct);
                if (inserted is not null) insertedAny = true;
            }

            if (!keys.Contains("first_draft_saved") && draftDatesByScenario.TryGetValue(enrollment.ScenarioId, out var draftAt))
            {
                var inserted = await TryInsertMessageAsync(
                    userId, enrollment.ScenarioId, enrollment.Id,
                    profile.TechLead,
                    triggerType: "first_draft_saved",
                    dedupeKey: "first_draft_saved",
                    body: TeamEventScriptCatalog.Interpolate(profile.FirstDraftSaved, enrollment.Scenario, team, company),
                    metadataJson: metaJson,
                    createdAt: draftAt,
                    ct);
                if (inserted is not null) insertedAny = true;
            }
        }

        return insertedAny;
    }

    private async Task EnsureBackfilledForEnrollmentsAsync(
        Guid userId,
        IReadOnlyList<SimulationEnrollmentEntity> enrollments,
        CancellationToken ct)
    {
        if (enrollments.Count == 0)
        {
            return;
        }

        var enrollmentIds = enrollments.Select(e => e.Id).ToList();
        var existingDedupeKeys = await _db.TeamFeedMessages
            .AsNoTracking()
            .Where(m => enrollmentIds.Contains(m.EnrollmentId) && m.DedupeKey != null)
            .Select(m => new { m.EnrollmentId, DedupeKey = m.DedupeKey! })
            .ToListAsync(ct);

        var keyLookup = existingDedupeKeys
            .GroupBy(x => x.EnrollmentId)
            .ToDictionary(g => g.Key, g => g.Select(x => x.DedupeKey).ToHashSet(StringComparer.Ordinal));

        var scenarioIds = enrollments.Select(e => e.ScenarioId).Distinct().ToList();
        var draftDatesByScenario = await _db.WorkspaceCodeDrafts
            .AsNoTracking()
            .Where(d => d.UserId == userId && scenarioIds.Contains(d.ScenarioId))
            .GroupBy(d => d.ScenarioId)
            .Select(g => new { ScenarioId = g.Key, EarliestAt = g.Min(d => d.CreatedAt) })
            .ToDictionaryAsync(x => x.ScenarioId, x => x.EarliestAt, ct);

        foreach (var enrollment in enrollments)
        {
            if (enrollment.Scenario is null)
            {
                continue;
            }

            keyLookup.TryGetValue(enrollment.Id, out var keys);
            keys ??= new HashSet<string>(StringComparer.Ordinal);

            var (company, team) = ParseContexts(enrollment.Scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(enrollment.Scenario, team, company);
            var metaJson = JsonSerializer.Serialize(new { ticketId = team.TicketId });

            if (!keys.Contains("kickoff:pm"))
            {
                await TryInsertMessageAsync(
                    userId, enrollment.ScenarioId, enrollment.Id,
                    profile.ProjectManager,
                    triggerType: "enrollment_kickoff",
                    dedupeKey: "kickoff:pm",
                    body: TeamEventScriptCatalog.Interpolate(profile.KickoffPm, enrollment.Scenario, team, company),
                    metadataJson: metaJson,
                    createdAt: enrollment.StartedAt,
                    ct);
            }

            if (!keys.Contains("kickoff:lead"))
            {
                await TryInsertMessageAsync(
                    userId, enrollment.ScenarioId, enrollment.Id,
                    profile.TechLead,
                    triggerType: "enrollment_kickoff",
                    dedupeKey: "kickoff:lead",
                    body: TeamEventScriptCatalog.Interpolate(profile.KickoffLead, enrollment.Scenario, team, company),
                    metadataJson: metaJson,
                    createdAt: enrollment.StartedAt.AddSeconds(15),
                    ct);
            }

            for (var i = 0; i < profile.ExtraPersonas.Count; i++)
            {
                var cp = profile.ExtraPersonas[i];
                if (string.IsNullOrWhiteSpace(cp.KickoffMessage)) continue;
                var key = $"kickoff:custom:{cp.Id}";
                if (keys.Contains(key)) continue;

                await TryInsertMessageAsync(
                    userId, enrollment.ScenarioId, enrollment.Id,
                    cp.Persona,
                    triggerType: "enrollment_kickoff",
                    dedupeKey: key,
                    body: TeamEventScriptCatalog.Interpolate(cp.KickoffMessage, enrollment.Scenario, team, company),
                    metadataJson: metaJson,
                    createdAt: enrollment.StartedAt.AddSeconds(25 + (i * 5)),
                    ct);
            }

            if (!keys.Contains("first_draft_saved") && draftDatesByScenario.TryGetValue(enrollment.ScenarioId, out var draftAt))
            {
                await TryInsertMessageAsync(
                    userId, enrollment.ScenarioId, enrollment.Id,
                    profile.TechLead,
                    triggerType: "first_draft_saved",
                    dedupeKey: "first_draft_saved",
                    body: TeamEventScriptCatalog.Interpolate(profile.FirstDraftSaved, enrollment.Scenario, team, company),
                    metadataJson: metaJson,
                    createdAt: draftAt,
                    ct);
            }
        }
    }

    private async Task<TeamFeedMessageEntity?> TryInsertMessageAsync(
        Guid userId,
        Guid scenarioId,
        Guid enrollmentId,
        TeamPersonaDto persona,
        string triggerType,
        string dedupeKey,
        string body,
        string metadataJson,
        DateTimeOffset createdAt,
        CancellationToken ct)
    {
        var exists = await _db.TeamFeedMessages
            .AsNoTracking()
            .AnyAsync(m => m.EnrollmentId == enrollmentId && m.DedupeKey == dedupeKey, ct);

        if (exists)
        {
            return null;
        }

        var entity = new TeamFeedMessageEntity
        {
            Id = Guid.NewGuid(),
            UserId = userId,
            ScenarioId = scenarioId,
            EnrollmentId = enrollmentId,
            MessageKind = TeamFeedConstants.MessageKinds.TeamUpdate,
            PersonaRole = persona.Role,
            AuthorName = persona.Name,
            AuthorTitle = persona.Title,
            TriggerType = triggerType,
            DedupeKey = dedupeKey,
            StatusBadge = null,
            Body = body,
            Blockers = null,
            MetadataJson = metadataJson,
            IsRead = false,
            CreatedAt = createdAt,
            UpdatedAt = createdAt
        };

        _db.TeamFeedMessages.Add(entity);

        try
        {
            await _db.SaveChangesAsync(ct);
            return entity;
        }
        catch (DbUpdateException ex) when (ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
        {
            _db.Entry(entity).State = EntityState.Detached;
            return null;
        }
    }

    private async Task<List<SimulationEnrollmentEntity>> LoadUserEnrollmentsAsync(Guid userId, CancellationToken ct)
    {
        // Slim projection: skips heavy StarterFiles and ProjectBrief JSONB columns not used by Team Feed.
        return await _db.SimulationEnrollments
            .AsNoTracking()
            .Where(e => e.UserId == userId && e.Status != EnrollmentStatus.Dropped && e.Scenario != null)
            .OrderByDescending(e => e.UpdatedAt)
            .Select(e => new SimulationEnrollmentEntity
            {
                Id = e.Id,
                UserId = e.UserId,
                ScenarioId = e.ScenarioId,
                Status = e.Status,
                StartedAt = e.StartedAt,
                PausedAt = e.PausedAt,
                ResumedAt = e.ResumedAt,
                CompletedAt = e.CompletedAt,
                DroppedAt = e.DroppedAt,
                ElapsedSeconds = e.ElapsedSeconds,
                PauseCount = e.PauseCount,
                CreatedAt = e.CreatedAt,
                UpdatedAt = e.UpdatedAt,
                Scenario = new ScenarioEntity
                {
                    Id = e.Scenario!.Id,
                    Code = e.Scenario.Code,
                    Title = e.Scenario.Title,
                    RoleTrack = e.Scenario.RoleTrack,
                    DifficultyLevel = e.Scenario.DifficultyLevel,
                    XpReward = e.Scenario.XpReward,
                    EstimatedMinutes = e.Scenario.EstimatedMinutes,
                    CompanyContext = e.Scenario.CompanyContext,
                    TeamContext = e.Scenario.TeamContext,
                    ProjectBrief = "{}",
                    StarterFiles = "[]"
                }
            })
            .ToListAsync(ct);
    }

    private async Task<List<TeamFeedMessageEntity>> LoadMessagesForEnrollmentsAsync(
        Guid userId,
        IReadOnlyList<SimulationEnrollmentEntity> enrollments,
        CancellationToken ct)
    {
        if (enrollments.Count == 0)
        {
            return [];
        }

        var enrollmentIds = enrollments.Select(e => e.Id).ToList();
        return await _db.TeamFeedMessages
            .AsNoTracking()
            .Where(m => m.UserId == userId && enrollmentIds.Contains(m.EnrollmentId))
            .OrderBy(m => m.CreatedAt)
            .ThenBy(m => m.Id)
            .ToListAsync(ct);
    }

    private static (TeamFeedOverviewDto Overview, IReadOnlyList<TeamFeedChannelDto> Channels) BuildOverviewAndChannels(
        IReadOnlyList<SimulationEnrollmentEntity> enrollments,
        IReadOnlyList<TeamFeedMessageEntity> messages)
    {
        var messagesByEnrollment = messages
            .GroupBy(m => m.EnrollmentId)
            .ToDictionary(g => g.Key, g => g.ToList());

        var channels = new List<TeamFeedChannelDto>(enrollments.Count);

        foreach (var enrollment in enrollments)
        {
            if (enrollment.Scenario is null)
            {
                continue;
            }

            var scenario = enrollment.Scenario;
            var (company, team) = ParseContexts(scenario);
            var profile = TeamEventScriptCatalog.ResolveProfile(scenario, team, company);
            var channelMessages = messagesByEnrollment.GetValueOrDefault(enrollment.Id) ?? [];

            var unreadCount = channelMessages.Count(m => !m.IsRead);
            var lastActivity = channelMessages.Count > 0
                ? channelMessages.Max(m => m.CreatedAt)
                : enrollment.UpdatedAt;

            channels.Add(new TeamFeedChannelDto(
                enrollment.Id,
                scenario.Id,
                scenario.Code,
                scenario.Title,
                team.TicketId,
                team.SquadName,
                company.Name,
                team.LeadRole,
                team.SprintGoal,
                scenario.DifficultyLevel.ToDbString(),
                enrollment.Status.ToDbString(),
                scenario.XpReward,
                enrollment.ElapsedSeconds,
                unreadCount,
                channelMessages.Count,
                lastActivity,
                [profile.ProjectManager, profile.TechLead, profile.QaTester, ..profile.ExtraPersonas.Select(c => c.Persona)]));
        }

        var orderedChannels = channels
            .OrderByDescending(c => c.EnrollmentStatus == "active")
            .ThenByDescending(c => c.EnrollmentStatus == "paused")
            .ThenByDescending(c => c.LastActivityAt)
            .ToList();

        var activeCount = enrollments.Count(e => e.Status == EnrollmentStatus.Active);
        var pausedCount = enrollments.Count(e => e.Status == EnrollmentStatus.Paused);
        var completedCount = enrollments.Count(e => e.Status == EnrollmentStatus.Completed);
        var earnedXp = enrollments
            .Where(e => e.Status == EnrollmentStatus.Completed && e.Scenario is not null)
            .Sum(e => e.Scenario!.XpReward);
        var totalUnreadCount = messages.Count(m => !m.IsRead);
        var totalReportsCount = messages.Count(m => m.MessageKind == TeamFeedConstants.MessageKinds.StatusReport);

        var overview = new TeamFeedOverviewDto(
            activeCount,
            pausedCount,
            completedCount,
            earnedXp,
            totalUnreadCount,
            totalReportsCount);

        return (overview, orderedChannels);
    }

    private static IReadOnlyList<TeamFeedMessageDto> FilterAndMapMessages(
        IEnumerable<TeamFeedMessageEntity> source,
        string? personaFilter,
        bool unreadOnly)
    {
        var query = source;

        if (unreadOnly)
        {
            query = query.Where(m => !m.IsRead);
        }

        if (!string.IsNullOrWhiteSpace(personaFilter) && !string.Equals(personaFilter.Trim(), "all", StringComparison.OrdinalIgnoreCase))
        {
            var normalized = personaFilter.Trim().ToLowerInvariant();
            if (normalized == "unread")
            {
                query = query.Where(m => !m.IsRead);
            }
            else
            {
                query = query.Where(m => string.Equals(m.PersonaRole, normalized, StringComparison.OrdinalIgnoreCase));
            }
        }

        return query.OrderBy(m => m.CreatedAt).ThenBy(m => m.Id).Select(MapMessage).ToList();
    }

    private static TeamFeedMessageDto MapMessage(TeamFeedMessageEntity entity)
    {
        var metadata = ParseJsonElement(entity.MetadataJson);
        return new TeamFeedMessageDto(
            entity.Id,
            entity.MessageKind,
            entity.PersonaRole,
            entity.AuthorName,
            entity.AuthorTitle,
            entity.TriggerType,
            entity.MessageKind == TeamFeedConstants.MessageKinds.StatusReport
                ? "Status Report"
                : TeamEventScriptCatalog.GetTriggerLabel(entity.TriggerType, metadata),
            entity.StatusBadge,
            entity.Body,
            entity.Blockers,
            metadata,
            entity.IsRead,
            entity.CreatedAt.ToUniversalTime());
    }

    private static TeamUpdateNotificationDto? BuildNotification(
        string scenarioCode,
        IReadOnlyList<TeamFeedMessageEntity> inserted)
    {
        if (inserted.Count == 0)
        {
            return null;
        }

        var latest = inserted[^1];
        var preview = latest.Body.Length > 92 ? latest.Body[..89].TrimEnd() + "..." : latest.Body;

        return new TeamUpdateNotificationDto(
            inserted.Count,
            latest.AuthorName,
            latest.AuthorTitle,
            latest.PersonaRole,
            preview,
            scenarioCode,
            $"/dashboard/team?scenario={Uri.EscapeDataString(scenarioCode)}");
    }

    private static int ParseMaxPassedFromKeys(IEnumerable<string> keys)
    {
        var max = 0;
        const string prefix = "tests_partial:hwm:";
        foreach (var key in keys)
        {
            if (key.StartsWith(prefix, StringComparison.Ordinal) &&
                int.TryParse(key.AsSpan(prefix.Length), out var val) &&
                val > max)
            {
                max = val;
            }
        }

        return max;
    }

    private static (ScenarioCompanyContextDto Company, ScenarioTeamContextDto Team) ParseContexts(ScenarioEntity scenario)
    {
        using var compDoc = ParseDoc(scenario.CompanyContext);
        var cRoot = compDoc.RootElement;
        var company = new ScenarioCompanyContextDto(
            GetString(cRoot, "name"),
            GetString(cRoot, "location"),
            GetString(cRoot, "industry"),
            GetString(cRoot, "summary"));

        using var teamDoc = ParseDoc(scenario.TeamContext);
        var tRoot = teamDoc.RootElement;
        var team = new ScenarioTeamContextDto(
            GetString(tRoot, "squadName"),
            GetString(tRoot, "leadRole"),
            GetString(tRoot, "ticketId"),
            GetString(tRoot, "sprintGoal"));

        return (company, team);
    }

    private static string GetString(JsonElement el, string prop)
    {
        return el.ValueKind == JsonValueKind.Object &&
               el.TryGetProperty(prop, out var val) &&
               val.ValueKind == JsonValueKind.String
            ? val.GetString() ?? string.Empty
            : string.Empty;
    }

    private static JsonDocument ParseDoc(string json)
    {
        try
        {
            return JsonDocument.Parse(string.IsNullOrWhiteSpace(json) ? "{}" : json);
        }
        catch (JsonException)
        {
            return JsonDocument.Parse("{}");
        }
    }

    private static JsonElement ParseJsonElement(string json)
    {
        using var doc = ParseDoc(json);
        return doc.RootElement.Clone();
    }
}
