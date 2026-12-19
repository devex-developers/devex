using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261218150004_AddTeamFeedMessages : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "team_feed_messages",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                message_kind = table.Column<string>(type: "text", nullable: false),
                persona_role = table.Column<string>(type: "text", nullable: false),
                author_name = table.Column<string>(type: "text", nullable: false),
                author_title = table.Column<string>(type: "text", nullable: false),
                trigger_type = table.Column<string>(type: "text", nullable: true),
                dedupe_key = table.Column<string>(type: "text", nullable: true),
                status_badge = table.Column<string>(type: "text", nullable: true),
                body = table.Column<string>(type: "text", nullable: false),
                blockers = table.Column<string>(type: "text", nullable: true),
                metadata_json = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'{}'::jsonb"),
                is_read = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_team_feed_messages", x => x.id);
                table.CheckConstraint("team_feed_messages_kind_check", "message_kind IN ('team_update', 'status_report')");
                table.CheckConstraint("team_feed_messages_persona_check", "persona_role IN ('project_manager', 'tech_lead', 'qa_tester', 'learner')");
                table.CheckConstraint("team_feed_messages_status_badge_check", "status_badge IS NULL OR status_badge IN ('on_track', 'blocked', 'ready_for_review')");
                table.ForeignKey(
                    name: "team_feed_messages_enrollment_id_fkey",
                    column: x => x.enrollment_id,
                    principalSchema: "public",
                    principalTable: "simulation_enrollments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "team_feed_messages_scenario_id_fkey",
                    column: x => x.scenario_id,
                    principalSchema: "public",
                    principalTable: "scenarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "team_feed_messages_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "neon_auth",
                    principalTable: "user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "idx_team_feed_messages_enrollment_created",
            schema: "public",
            table: "team_feed_messages",
            columns: new[] { "enrollment_id", "created_at" });

        migrationBuilder.CreateIndex(
            name: "idx_team_feed_messages_user_unread",
            schema: "public",
            table: "team_feed_messages",
            columns: new[] { "user_id", "is_read" },
            filter: "is_read = FALSE");

        migrationBuilder.CreateIndex(
            name: "IX_team_feed_messages_scenario_id",
            schema: "public",
            table: "team_feed_messages",
            column: "scenario_id");

        migrationBuilder.CreateIndex(
            name: "team_feed_messages_enrollment_dedupe_key",
            schema: "public",
            table: "team_feed_messages",
            columns: new[] { "enrollment_id", "dedupe_key" },
            unique: true,
            filter: "dedupe_key IS NOT NULL");

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION public.set_updated_at()
            RETURNS TRIGGER AS $$
            BEGIN
              NEW.updated_at = NOW();
              RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;

            DROP TRIGGER IF EXISTS trg_team_feed_messages_updated_at ON public.team_feed_messages;
            CREATE TRIGGER trg_team_feed_messages_updated_at
              BEFORE UPDATE ON public.team_feed_messages
              FOR EACH ROW
              EXECUTE FUNCTION public.set_updated_at();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS trg_team_feed_messages_updated_at ON public.team_feed_messages;
            """);

        migrationBuilder.DropTable(
            name: "team_feed_messages",
            schema: "public");
    }
}
