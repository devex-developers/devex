using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261220041702_AddSimulatedPullRequests : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "simulated_pull_requests",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                enrollment_id = table.Column<Guid>(type: "uuid", nullable: true),
                head_submission_id = table.Column<Guid>(type: "uuid", nullable: false),
                pr_number = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                source_branch = table.Column<string>(type: "text", nullable: false),
                target_branch = table.Column<string>(type: "text", nullable: false, defaultValue: "main"),
                title = table.Column<string>(type: "text", nullable: false),
                description = table.Column<string>(type: "text", nullable: true),
                status = table.Column<string>(type: "text", nullable: false),
                push_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                merged_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_simulated_pull_requests", x => x.id);
                table.CheckConstraint("simulated_pull_requests_push_count_positive", "push_count >= 1");
                table.CheckConstraint("simulated_pull_requests_status_check", "status IN ('changes_requested', 'approved', 'merged')");
                table.ForeignKey(
                    name: "simulated_pull_requests_enrollment_id_fkey",
                    column: x => x.enrollment_id,
                    principalSchema: "public",
                    principalTable: "simulation_enrollments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "simulated_pull_requests_head_submission_id_fkey",
                    column: x => x.head_submission_id,
                    principalSchema: "public",
                    principalTable: "task_submissions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "simulated_pull_requests_scenario_id_fkey",
                    column: x => x.scenario_id,
                    principalSchema: "public",
                    principalTable: "scenarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "simulated_pull_requests_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "neon_auth",
                    principalTable: "user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "pull_request_comments",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                pull_request_id = table.Column<Guid>(type: "uuid", nullable: false),
                submission_id = table.Column<Guid>(type: "uuid", nullable: true),
                parent_comment_id = table.Column<Guid>(type: "uuid", nullable: true),
                author_role = table.Column<string>(type: "text", nullable: false),
                author_name = table.Column<string>(type: "text", nullable: false),
                author_title = table.Column<string>(type: "text", nullable: false),
                comment_kind = table.Column<string>(type: "text", nullable: false),
                verdict = table.Column<string>(type: "text", nullable: true),
                severity = table.Column<string>(type: "text", nullable: true),
                file_path = table.Column<string>(type: "text", nullable: true),
                line_number = table.Column<int>(type: "integer", nullable: true),
                code_snippet = table.Column<string>(type: "text", nullable: true),
                body = table.Column<string>(type: "text", nullable: false),
                is_resolved = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_pull_request_comments", x => x.id);
                table.CheckConstraint("pull_request_comments_author_role_check", "author_role IN ('tech_lead', 'qa_tester', 'project_manager', 'learner')");
                table.CheckConstraint("pull_request_comments_kind_check", "comment_kind IN ('review_summary', 'inline', 'reply')");
                table.CheckConstraint("pull_request_comments_severity_check", "severity IS NULL OR severity IN ('blocking', 'suggestion', 'praise')");
                table.CheckConstraint("pull_request_comments_verdict_check", "verdict IS NULL OR verdict IN ('approved', 'changes_requested', 'commented')");
                table.ForeignKey(
                    name: "pull_request_comments_parent_comment_id_fkey",
                    column: x => x.parent_comment_id,
                    principalSchema: "public",
                    principalTable: "pull_request_comments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "pull_request_comments_pull_request_id_fkey",
                    column: x => x.pull_request_id,
                    principalSchema: "public",
                    principalTable: "simulated_pull_requests",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "pull_request_comments_submission_id_fkey",
                    column: x => x.submission_id,
                    principalSchema: "public",
                    principalTable: "task_submissions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "idx_pull_request_comments_pr_created",
            schema: "public",
            table: "pull_request_comments",
            columns: new[] { "pull_request_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "IX_pull_request_comments_parent_comment_id",
            schema: "public",
            table: "pull_request_comments",
            column: "parent_comment_id");

        migrationBuilder.CreateIndex(
            name: "IX_pull_request_comments_submission_id",
            schema: "public",
            table: "pull_request_comments",
            column: "submission_id");

        migrationBuilder.CreateIndex(
            name: "idx_simulated_pull_requests_scenario_id",
            schema: "public",
            table: "simulated_pull_requests",
            column: "scenario_id");

        migrationBuilder.CreateIndex(
            name: "IX_simulated_pull_requests_enrollment_id",
            schema: "public",
            table: "simulated_pull_requests",
            column: "enrollment_id");

        migrationBuilder.CreateIndex(
            name: "IX_simulated_pull_requests_head_submission_id",
            schema: "public",
            table: "simulated_pull_requests",
            column: "head_submission_id");

        migrationBuilder.CreateIndex(
            name: "simulated_pull_requests_user_scenario_key",
            schema: "public",
            table: "simulated_pull_requests",
            columns: new[] { "user_id", "scenario_id" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "pull_request_comments",
            schema: "public");

        migrationBuilder.DropTable(
            name: "simulated_pull_requests",
            schema: "public");
    }
}
