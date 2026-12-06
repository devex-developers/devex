using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore.Migrations;
using devex.Data.Entities;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261206084952_InitialDeveloperProfiles : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.EnsureSchema(
            name: "public");

        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .Annotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner");

        migrationBuilder.CreateTable(
            name: "developer_profiles",
            schema: "public",
            columns: table => new
            {
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<UserRole>(type: "public.user_role", nullable: false, defaultValue: UserRole.Learner),
                display_name = table.Column<string>(type: "text", nullable: false),
                username = table.Column<string>(type: "text", nullable: true),
                bio = table.Column<string>(type: "text", nullable: true),
                experience_level = table.Column<ExperienceLevel>(type: "public.experience_level", nullable: false, defaultValue: ExperienceLevel.Student),
                school_or_organization = table.Column<string>(type: "text", nullable: true),
                github_url = table.Column<string>(type: "text", nullable: true),
                portfolio_url = table.Column<string>(type: "text", nullable: true),
                skills = table.Column<List<string>>(type: "text[]", nullable: false, defaultValueSql: "ARRAY['C#', '.NET']::text[]"),
                is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                deactivated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_developer_profiles", x => x.user_id);
                table.CheckConstraint("developer_profiles_username_format", "username IS NULL OR username ~ '^[a-zA-Z0-9_-]{3,30}$'");
                table.ForeignKey(
                    name: "developer_profiles_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "neon_auth",
                    principalTable: "user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "developer_profiles_username_key",
            schema: "public",
            table: "developer_profiles",
            column: "username",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "idx_developer_profiles_is_active",
            schema: "public",
            table: "developer_profiles",
            column: "is_active");

        migrationBuilder.CreateIndex(
            name: "idx_developer_profiles_role",
            schema: "public",
            table: "developer_profiles",
            column: "role");

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION public.set_updated_at()
            RETURNS TRIGGER AS $$
            BEGIN
              NEW.updated_at = NOW();
              RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;

            DROP TRIGGER IF EXISTS trg_developer_profiles_updated_at ON public.developer_profiles;
            CREATE TRIGGER trg_developer_profiles_updated_at
              BEFORE UPDATE ON public.developer_profiles
              FOR EACH ROW
              EXECUTE FUNCTION public.set_updated_at();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS trg_developer_profiles_updated_at ON public.developer_profiles;
            DROP FUNCTION IF EXISTS public.set_updated_at();
            """);

        migrationBuilder.DropTable(
            name: "developer_profiles",
            schema: "public");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:Enum:public.experience_level", "career_shifter,fresh_graduate,junior_developer,student")
            .OldAnnotation("Npgsql:Enum:public.user_role", "admin,content_creator,learner");
    }
}
