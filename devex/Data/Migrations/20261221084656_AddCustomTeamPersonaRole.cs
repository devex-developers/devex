using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261221084656_AddCustomTeamPersonaRole : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "team_feed_messages_persona_check",
            schema: "public",
            table: "team_feed_messages");

        migrationBuilder.DropCheckConstraint(
            name: "pull_request_comments_author_role_check",
            schema: "public",
            table: "pull_request_comments");

        migrationBuilder.AddCheckConstraint(
            name: "team_feed_messages_persona_check",
            schema: "public",
            table: "team_feed_messages",
            sql: "persona_role IN ('project_manager', 'tech_lead', 'qa_tester', 'teammate', 'learner')");

        migrationBuilder.AddCheckConstraint(
            name: "pull_request_comments_author_role_check",
            schema: "public",
            table: "pull_request_comments",
            sql: "author_role IN ('tech_lead', 'qa_tester', 'project_manager', 'teammate', 'learner')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "team_feed_messages_persona_check",
            schema: "public",
            table: "team_feed_messages");

        migrationBuilder.DropCheckConstraint(
            name: "pull_request_comments_author_role_check",
            schema: "public",
            table: "pull_request_comments");

        migrationBuilder.AddCheckConstraint(
            name: "team_feed_messages_persona_check",
            schema: "public",
            table: "team_feed_messages",
            sql: "persona_role IN ('project_manager', 'tech_lead', 'qa_tester', 'learner')");

        migrationBuilder.AddCheckConstraint(
            name: "pull_request_comments_author_role_check",
            schema: "public",
            table: "pull_request_comments",
            sql: "author_role IN ('tech_lead', 'qa_tester', 'project_manager', 'learner')");
    }
}
