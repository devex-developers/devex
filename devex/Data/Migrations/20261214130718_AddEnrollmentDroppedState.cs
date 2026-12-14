using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261214130718_AddEnrollmentDroppedState : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .Annotation("Npgsql:Enum:public.enrollment_status", "active,completed,dropped,paused")
            .Annotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .Annotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .Annotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner")
            .OldAnnotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .OldAnnotation("Npgsql:Enum:public.enrollment_status", "active,completed,paused")
            .OldAnnotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .OldAnnotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .OldAnnotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "dropped_at",
            schema: "public",
            table: "simulation_enrollments",
            type: "timestamp with time zone",
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "dropped_at",
            schema: "public",
            table: "simulation_enrollments");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .Annotation("Npgsql:Enum:public.enrollment_status", "active,completed,paused")
            .Annotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .Annotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .Annotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner")
            .OldAnnotation("Npgsql:Enum:public.difficulty_level", "advanced,beginner,intermediate")
            .OldAnnotation("Npgsql:Enum:public.enrollment_status", "active,completed,dropped,paused")
            .OldAnnotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .OldAnnotation("Npgsql:Enum:public.scenario_source", "built_in,community")
            .OldAnnotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner");
    }
}
