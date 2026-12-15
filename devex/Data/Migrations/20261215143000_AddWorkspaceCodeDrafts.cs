using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261215143000_AddWorkspaceCodeDrafts : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "workspace_code_drafts",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                file_path = table.Column<string>(type: "text", nullable: false),
                code_content = table.Column<string>(type: "text", nullable: false),
                language = table.Column<string>(type: "text", nullable: false, defaultValue: "csharp"),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_workspace_code_drafts", x => x.id);
                table.ForeignKey(
                    name: "workspace_code_drafts_scenario_id_fkey",
                    column: x => x.scenario_id,
                    principalSchema: "public",
                    principalTable: "scenarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "workspace_code_drafts_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "neon_auth",
                    principalTable: "user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "idx_workspace_code_drafts_scenario_id",
            schema: "public",
            table: "workspace_code_drafts",
            column: "scenario_id");

        migrationBuilder.CreateIndex(
            name: "workspace_code_drafts_user_scenario_file_key",
            schema: "public",
            table: "workspace_code_drafts",
            columns: new[] { "user_id", "scenario_id", "file_path" },
            unique: true);

        migrationBuilder.Sql("""
            CREATE OR REPLACE FUNCTION public.set_updated_at()
            RETURNS TRIGGER AS $$
            BEGIN
              NEW.updated_at = NOW();
              RETURN NEW;
            END;
            $$ LANGUAGE plpgsql;

            DROP TRIGGER IF EXISTS trg_workspace_code_drafts_updated_at ON public.workspace_code_drafts;
            CREATE TRIGGER trg_workspace_code_drafts_updated_at
              BEFORE UPDATE ON public.workspace_code_drafts
              FOR EACH ROW
              EXECUTE FUNCTION public.set_updated_at();
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            DROP TRIGGER IF EXISTS trg_workspace_code_drafts_updated_at ON public.workspace_code_drafts;
            """);

        migrationBuilder.DropTable(
            name: "workspace_code_drafts",
            schema: "public");
    }
}
