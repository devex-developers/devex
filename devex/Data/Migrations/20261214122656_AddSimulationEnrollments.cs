using System;
using Microsoft.EntityFrameworkCore.Migrations;
using devex.Data.Entities;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261214122656_AddSimulationEnrollments : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .Annotation("Npgsql:Enum:public.enrollment_status", "active,completed,paused")
            .Annotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .Annotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .Annotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner")
            .OldAnnotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .OldAnnotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .OldAnnotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .OldAnnotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner");

        migrationBuilder.CreateTable(
            name: "simulation_enrollments",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<EnrollmentStatus>(type: "public.enrollment_status", nullable: false, defaultValue: EnrollmentStatus.Active),
                started_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                paused_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                resumed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                elapsed_seconds = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                pause_count = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_simulation_enrollments", x => x.id);
                table.CheckConstraint("simulation_enrollments_elapsed_seconds_non_negative", "elapsed_seconds >= 0");
                table.CheckConstraint("simulation_enrollments_pause_count_non_negative", "pause_count >= 0");
                table.ForeignKey(
                    name: "simulation_enrollments_scenario_id_fkey",
                    column: x => x.scenario_id,
                    principalSchema: "public",
                    principalTable: "scenarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "simulation_enrollments_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "neon_auth",
                    principalTable: "user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "idx_simulation_enrollments_scenario_id",
            schema: "public",
            table: "simulation_enrollments",
            column: "scenario_id");

        migrationBuilder.CreateIndex(
            name: "idx_simulation_enrollments_user_status",
            schema: "public",
            table: "simulation_enrollments",
            columns: new[] { "user_id", "status" });

        migrationBuilder.CreateIndex(
            name: "simulation_enrollments_user_scenario_key",
            schema: "public",
            table: "simulation_enrollments",
            columns: new[] { "user_id", "scenario_id" },
            unique: true);

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION public.set_updated_at()
            RETURNS TRIGGER AS $$
            BEGIN
              NEW.updated_at = NOW();
              RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;

            DROP TRIGGER IF EXISTS trg_simulation_enrollments_updated_at ON public.simulation_enrollments;
            CREATE TRIGGER trg_simulation_enrollments_updated_at
              BEFORE UPDATE ON public.simulation_enrollments
              FOR EACH ROW
              EXECUTE FUNCTION public.set_updated_at();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS trg_simulation_enrollments_updated_at ON public.simulation_enrollments;
            """);

        migrationBuilder.DropTable(
            name: "simulation_enrollments",
            schema: "public");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .Annotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .Annotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .Annotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner")
            .OldAnnotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .OldAnnotation("Npgsql:Enum:public.enrollment_status", "active,completed,paused")
            .OldAnnotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .OldAnnotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .OldAnnotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner");
    }
}
