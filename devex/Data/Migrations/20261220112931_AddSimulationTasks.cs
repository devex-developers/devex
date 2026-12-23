using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261220112931_AddSimulationTasks : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "simulation_tasks",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                enrollment_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                scenario_id = table.Column<Guid>(type: "uuid", nullable: false),
                requirement_id = table.Column<string>(type: "text", nullable: false),
                task_key = table.Column<string>(type: "text", nullable: false),
                title = table.Column<string>(type: "text", nullable: false),
                description = table.Column<string>(type: "text", nullable: false),
                acceptance_criteria = table.Column<string>(type: "jsonb", nullable: false, defaultValueSql: "'[]'::jsonb"),
                status = table.Column<string>(type: "text", nullable: false, defaultValue: "todo"),
                sort_order = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                due_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                assigned_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                status_changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                completed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                updated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_simulation_tasks", x => x.id);
                table.CheckConstraint("simulation_tasks_status_check", "status IN ('todo', 'in_progress', 'in_review', 'done')");
                table.ForeignKey(
                    name: "simulation_tasks_enrollment_id_fkey",
                    column: x => x.enrollment_id,
                    principalSchema: "public",
                    principalTable: "simulation_enrollments",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "simulation_tasks_scenario_id_fkey",
                    column: x => x.scenario_id,
                    principalSchema: "public",
                    principalTable: "scenarios",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "simulation_tasks_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "neon_auth",
                    principalTable: "user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateTable(
            name: "task_status_history",
            schema: "public",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false, defaultValueSql: "gen_random_uuid()"),
                task_id = table.Column<Guid>(type: "uuid", nullable: false),
                user_id = table.Column<Guid>(type: "uuid", nullable: false),
                from_status = table.Column<string>(type: "text", nullable: true),
                to_status = table.Column<string>(type: "text", nullable: false),
                changed_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "NOW()"),
                note = table.Column<string>(type: "text", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_task_status_history", x => x.id);
                table.CheckConstraint("task_status_history_from_status_check", "from_status IS NULL OR from_status IN ('todo', 'in_progress', 'in_review', 'done')");
                table.CheckConstraint("task_status_history_to_status_check", "to_status IN ('todo', 'in_progress', 'in_review', 'done')");
                table.ForeignKey(
                    name: "task_status_history_task_id_fkey",
                    column: x => x.task_id,
                    principalSchema: "public",
                    principalTable: "simulation_tasks",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
                table.ForeignKey(
                    name: "task_status_history_user_id_fkey",
                    column: x => x.user_id,
                    principalSchema: "neon_auth",
                    principalTable: "user",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "idx_simulation_tasks_enrollment_status",
            schema: "public",
            table: "simulation_tasks",
            columns: new[] { "enrollment_id", "status" });

        migrationBuilder.CreateIndex(
            name: "idx_simulation_tasks_user_scenario_sort",
            schema: "public",
            table: "simulation_tasks",
            columns: new[] { "user_id", "scenario_id", "sort_order" });

        migrationBuilder.CreateIndex(
            name: "IX_simulation_tasks_scenario_id",
            schema: "public",
            table: "simulation_tasks",
            column: "scenario_id");

        migrationBuilder.CreateIndex(
            name: "simulation_tasks_enrollment_requirement_key",
            schema: "public",
            table: "simulation_tasks",
            columns: new[] { "enrollment_id", "requirement_id" },
            unique: true);

        migrationBuilder.CreateIndex(
            name: "idx_task_status_history_task_changed",
            schema: "public",
            table: "task_status_history",
            columns: new[] { "task_id", "changed_at" });

        migrationBuilder.CreateIndex(
            name: "IX_task_status_history_user_id",
            schema: "public",
            table: "task_status_history",
            column: "user_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "task_status_history",
            schema: "public");

        migrationBuilder.DropTable(
            name: "simulation_tasks",
            schema: "public");
    }
}
