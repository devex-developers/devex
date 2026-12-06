using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using devex.Data.Entities;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261206085038_AddScenarios : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .Annotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .Annotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .Annotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner")
            .OldAnnotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .OldAnnotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner");

        migrationBuilder.CreateTable(
            name: "scenarios",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                code = table.Column<string>(type: "text", nullable: false),
                title = table.Column<string>(type: "text", nullable: false),
                role_track = table.Column<string>(type: "text", nullable: false),
                difficulty_level = table.Column<DifficultyLevel>(type: "public.difficulty_level", nullable: false),
                source_type = table.Column<ScenarioSource>(type: "public.scenario_source", nullable: false, defaultValue: ScenarioSource.BuiltIn),
                xp_reward = table.Column<int>(type: "integer", nullable: false),
                estimated_minutes = table.Column<int>(type: "integer", nullable: false),
                required_skills = table.Column<List<string>>(type: "text[]", nullable: false),
                company_context = table.Column<string>(type: "jsonb", nullable: false),
                team_context = table.Column<string>(type: "jsonb", nullable: false),
                project_brief = table.Column<string>(type: "jsonb", nullable: false),
                starter_files = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb"),
                is_published = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                created_by = table.Column<Guid>(type: "uuid", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_scenarios", x => x.id);
                table.ForeignKey(
                    name: "scenarios_created_by_fkey",
                    column: x => x.created_by,
                    principalSchema: "neon_auth",
                    principalTable: "user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.SetNull);
            });

        migrationBuilder.CreateIndex(
            name: "idx_scenarios_difficulty_published",
            schema: "public",
            table: "scenarios",
            columns: new[] { "difficulty_level", "is_published" });

        migrationBuilder.CreateIndex(
            name: "idx_scenarios_required_skills",
            schema: "public",
            table: "scenarios",
            column: "required_skills")
            .Annotation("Npgsql:IndexMethod", "gin");

        migrationBuilder.CreateIndex(
            name: "IX_scenarios_created_by",
            schema: "public",
            table: "scenarios",
            column: "created_by");

        migrationBuilder.CreateIndex(
            name: "scenarios_code_key",
            schema: "public",
            table: "scenarios",
            column: "code",
            unique: true);

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION public.set_updated_at()
            RETURNS TRIGGER AS $$
            BEGIN
              NEW.updated_at = NOW();
              RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;

            DROP TRIGGER IF EXISTS trg_scenarios_updated_at ON public.scenarios;
            CREATE TRIGGER trg_scenarios_updated_at
              BEFORE UPDATE ON public.scenarios
              FOR EACH ROW
              EXECUTE FUNCTION public.set_updated_at();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS trg_scenarios_updated_at ON public.scenarios;
            """);

        migrationBuilder.DropTable(
            name: "scenarios",
            schema: "public");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .Annotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner")
            .OldAnnotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .OldAnnotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .OldAnnotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .OldAnnotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner");
    }
}
