using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261219133705_AddTaskSubmissions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "task_submissions",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                enrollment_id = table.Column<Guid>(type: "uuid", nullable: true),
                attempt_number = table.Column<int>(type: "integer", nullable: false),
                parent_submission_id = table.Column<Guid>(type: "uuid", nullable: true),
                revision_note = table.Column<string>(type: "text", nullable: true),
                status = table.Column<string>(type: "text", nullable: false),
                score = table.Column<int>(type: "integer", nullable: false),
                rating = table.Column<string>(type: "text", nullable: false),
                compiled = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                timed_out = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                memory_exceeded = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                passed_tests = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                total_tests = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                compile_ms = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                execution_ms = table.Column<long>(type: "bigint", nullable: false, defaultValue: 0L),
                code_snapshot_json = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb"),
                feedback_json = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_task_submissions", x => x.id);
                table.CheckConstraint("task_submissions_attempt_positive", "attempt_number >= 1");
                table.CheckConstraint("task_submissions_score_range", "score >= 0 AND score <= 100");
                table.CheckConstraint("task_submissions_status_check", "status IN ('passed', 'needs_revision', 'compile_error', 'runtime_error')");
                table.CheckConstraint("task_submissions_tests_non_negative", "passed_tests >= 0 AND total_tests >= 0 AND passed_tests <= total_tests");
                table.ForeignKey(
                    name: "task_submissions_enrollment_id_fkey",
                    column: x => x.enrollment_id,
                    principalSchema: "public",
                    principalTable: "simulation_enrollments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "task_submissions_parent_submission_id_fkey",
                    column: x => x.parent_submission_id,
                    principalSchema: "public",
                    principalTable: "task_submissions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
                table.ForeignKey(
                    name: "task_submissions_scenario_id_fkey",
                    column: x => x.scenario_id,
                    principalSchema: "public",
                    principalTable: "scenarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "task_submissions_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "neon_auth",
                    principalTable: "user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "idx_task_submissions_scenario_id",
            schema: "public",
            table: "task_submissions",
            column: "scenario_id");

        migrationBuilder.CreateIndex(
            name: "idx_task_submissions_user_scenario_created",
            schema: "public",
            table: "task_submissions",
            columns: new[] { "user_id", "scenario_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "IX_task_submissions_enrollment_id",
            schema: "public",
            table: "task_submissions",
            column: "enrollment_id");

        migrationBuilder.CreateIndex(
            name: "IX_task_submissions_parent_submission_id",
            schema: "public",
            table: "task_submissions",
            column: "parent_submission_id");

        migrationBuilder.CreateIndex(
            name: "task_submissions_user_scenario_attempt_key",
            schema: "public",
            table: "task_submissions",
            columns: new[] { "user_id", "scenario_id", "attempt_number" },
            unique: true);

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION public.set_updated_at()
            RETURNS TRIGGER AS $$
            BEGIN
              NEW.updated_at = NOW();
              RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;

            DROP TRIGGER IF EXISTS trg_task_submissions_updated_at ON public.task_submissions;
            CREATE TRIGGER trg_task_submissions_updated_at
              BEFORE UPDATE ON public.task_submissions
              FOR EACH ROW
              EXECUTE FUNCTION public.set_updated_at();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS trg_task_submissions_updated_at ON public.task_submissions;
            """);

        migrationBuilder.DropTable(
            name: "task_submissions",
            schema: "public");
    }
}
