using devex.Data.Entities;
using devex.Models;
using devex.Services;

namespace devex.Tests;

[TestFixture]
public sealed class TeamEventScriptCatalogTests
{
    private static ScenarioEntity CreateScenario(string code = "SCEN-CS-001", string teamContextJson = "{}") => new()
    {
        Id = Guid.NewGuid(),
        Code = code,
        Title = "Invoice Rounding Fix",
        TeamContext = teamContextJson
    };

    private static ScenarioTeamContextDto CreateTeamContext() => new(
        SquadName: "Billing Squad",
        LeadRole: "Principal Engineer",
        TicketId: "BILL-402",
        SprintGoal: "Eliminate rounding drift");

    private static ScenarioCompanyContextDto CreateCompanyContext() => new(
        Name: "Northwind Fintech",
        Location: "Manila",
        Industry: "FinTech",
        Summary: "Digital payments platform.");

    [Test]
    public void ResolveProfile_WithTeamScriptOverrides_AppliesNamesCustomPersonasAndBlockedHints()
    {
        var teamContextJson = """
            {
              "teamScripts": {
                "pmName": "Dana Cruz",
                "pmTitle": "Delivery Manager",
                "leadName": "Rafael Tan",
                "qaName": "Mina Reyes",
                "kickoffPm": "Welcome to {TicketId}!",
                "customPersonas": [
                  { "id": "sec", "name": "Leo Vance", "title": "Security Reviewer", "kickoffMessage": "Check auth." },
                  { "id": "sec", "name": "Priya Nair", "title": "DBA" },
                  { "name": "Third Teammate" },
                  { "name": "Fourth Teammate" },
                  { "name": "Fifth Teammate" },
                  { "name": "Sixth Teammate" },
                  { "name": "Seventh Overflow" }
                ],
                "blockedHints": [
                  {
                    "keywords": ["rounding", "decimal"],
                    "reply": "Check MidpointRounding.AwayFromZero.",
                    "speakerId": "sec"
                  }
                ]
              }
            }
            """;

        var profile = TeamEventScriptCatalog.ResolveProfile(
            CreateScenario(teamContextJson: teamContextJson),
            CreateTeamContext(),
            CreateCompanyContext());

        Assert.Multiple(() =>
        {
            Assert.That(profile.ProjectManager.Name, Is.EqualTo("Dana Cruz"));
            Assert.That(profile.ProjectManager.Title, Is.EqualTo("Delivery Manager"));
            Assert.That(profile.ProjectManager.AvatarInitials, Is.EqualTo("DC"));
            Assert.That(profile.TechLead.Name, Is.EqualTo("Rafael Tan"));
            Assert.That(profile.TechLead.Title, Is.EqualTo("Principal Engineer"));
            Assert.That(profile.QaTester.Name, Is.EqualTo("Mina Reyes"));
            Assert.That(profile.KickoffPm, Is.EqualTo("Welcome to {TicketId}!"));

            // Capped at 6 custom personas, duplicate id falls back to custom-2
            Assert.That(profile.ExtraPersonas, Has.Count.EqualTo(6));
            Assert.That(profile.ExtraPersonas[0].Id, Is.EqualTo("sec"));
            Assert.That(profile.ExtraPersonas[1].Id, Is.EqualTo("custom-2"));

            Assert.That(profile.BlockedHints, Has.Count.EqualTo(1));
            Assert.That(profile.BlockedHints[0].SpeakerId, Is.EqualTo("sec"));
        });
    }

    [Test]
    public void ResolveProfile_WithMalformedTeamContextJson_FallsBackToBuiltInProfile()
    {
        var fallback = TeamEventScriptCatalog.ResolveProfile(
            CreateScenario(teamContextJson: "{invalid-json"),
            CreateTeamContext(),
            CreateCompanyContext());

        var baseline = TeamEventScriptCatalog.ResolveProfile(
            CreateScenario(teamContextJson: "{}"),
            CreateTeamContext(),
            CreateCompanyContext());

        Assert.Multiple(() =>
        {
            Assert.That(fallback.ProjectManager, Is.EqualTo(baseline.ProjectManager));
            Assert.That(fallback.TechLead, Is.EqualTo(baseline.TechLead));
            Assert.That(fallback.QaTester, Is.EqualTo(baseline.QaTester));
        });
    }

    [Test]
    public void Interpolate_ReplacesAllPlaceholdersAndUsesDiagnosticFallbackWhenNull()
    {
        var template = "{ScenarioCode}|{ScenarioTitle}|{CompanyName}|{SquadName}|{TicketId}|{LeadRole}|{SprintGoal}|{PassedCount}/{TotalCount}|{FirstDiagnostic}";

        var withDiagnostic = TeamEventScriptCatalog.Interpolate(
            template,
            CreateScenario(),
            CreateTeamContext(),
            CreateCompanyContext(),
            passedCount: 3,
            totalCount: 5,
            firstDiagnostic: "CS0103");

        var withoutDiagnostic = TeamEventScriptCatalog.Interpolate(
            "Build failed: {FirstDiagnostic}",
            CreateScenario(),
            CreateTeamContext(),
            CreateCompanyContext());

        Assert.Multiple(() =>
        {
            Assert.That(
                withDiagnostic,
                Is.EqualTo("SCEN-CS-001|Invoice Rounding Fix|Northwind Fintech|Billing Squad|BILL-402|Principal Engineer|Eliminate rounding drift|3/5|CS0103"));
            Assert.That(withoutDiagnostic, Is.EqualTo("Build failed: a compiler error"));
        });
    }

    [Test]
    public void ResolveSpeaker_ResolvesBuiltInCustomAndFallbackSpeakers()
    {
        var teamContextJson = """
            {
              "teamScripts": {
                "customPersonas": [
                  { "id": "security_eng", "name": "Leo Vance", "title": "Security Engineer" }
                ]
              }
            }
            """;

        var profile = TeamEventScriptCatalog.ResolveProfile(
            CreateScenario(teamContextJson: teamContextJson),
            CreateTeamContext(),
            CreateCompanyContext());

        Assert.Multiple(() =>
        {
            Assert.That(TeamEventScriptCatalog.ResolveSpeaker(profile, TeamFeedConstants.PersonaRoles.ProjectManager), Is.EqualTo(profile.ProjectManager));
            Assert.That(TeamEventScriptCatalog.ResolveSpeaker(profile, TeamFeedConstants.PersonaRoles.QaTester), Is.EqualTo(profile.QaTester));
            Assert.That(TeamEventScriptCatalog.ResolveSpeaker(profile, "SECURITY_ENG").Name, Is.EqualTo("Leo Vance"));
            Assert.That(TeamEventScriptCatalog.ResolveSpeaker(profile, "unknown-id"), Is.EqualTo(profile.TechLead));
            Assert.That(TeamEventScriptCatalog.ResolveSpeaker(profile, null), Is.EqualTo(profile.TechLead));
        });
    }

    [Test]
    public void MatchBlockedReplyWithSpeaker_MatchesKeywordOrCyclesFallbackHints()
    {
        var teamContextJson = """
            {
              "teamScripts": {
                "customPersonas": [
                  { "id": "qa_lead", "name": "Samira Patel", "title": "QA Lead" }
                ],
                "blockedHints": [
                  {
                    "keywords": ["timeout", "deadlock"],
                    "reply": "Check for lock ordering issues.",
                    "speakerId": "qa_lead"
                  }
                ]
              }
            }
            """;

        var profile = TeamEventScriptCatalog.ResolveProfile(
            CreateScenario(teamContextJson: teamContextJson),
            CreateTeamContext(),
            CreateCompanyContext());

        var (matchedSpeaker, matchedReply) = TeamEventScriptCatalog.MatchBlockedReplyWithSpeaker(
            profile,
            summary: "Investigating intermittent issue",
            blockers: "Hit a DEADLOCK under load",
            priorBlockedCount: 0);

        var (fallbackSpeaker0, fallbackReply0) = TeamEventScriptCatalog.MatchBlockedReplyWithSpeaker(
            profile,
            summary: "Still stuck",
            blockers: "Unclear edge case",
            priorBlockedCount: 0);

        var (fallbackSpeaker1, fallbackReply1) = TeamEventScriptCatalog.MatchBlockedReplyWithSpeaker(
            profile,
            summary: "Still stuck",
            blockers: "Unclear edge case",
            priorBlockedCount: 1);

        Assert.Multiple(() =>
        {
            Assert.That(matchedSpeaker.Name, Is.EqualTo("Samira Patel"));
            Assert.That(matchedReply, Is.EqualTo("Check for lock ordering issues."));
            Assert.That(fallbackSpeaker0, Is.EqualTo(profile.TechLead));
            Assert.That(fallbackReply0, Is.EqualTo(profile.BlockedFallbackHints[0]));
            Assert.That(fallbackSpeaker1, Is.EqualTo(profile.TechLead));
            Assert.That(fallbackReply1, Is.EqualTo(profile.BlockedFallbackHints[1 % profile.BlockedFallbackHints.Count]));
        });
    }
}
