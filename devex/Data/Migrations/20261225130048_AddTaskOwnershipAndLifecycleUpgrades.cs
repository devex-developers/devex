using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace devex.Data.Migrations;

/// <inheritdoc />
public partial class _20261225130048_AddTaskOwnershipAndLifecycleUpgrades : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "actor_name",
            schema: "public",
            table: "task_status_history",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "actor_role",
            schema: "public",
            table: "task_status_history",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "change_source",
            schema: "public",
            table: "task_status_history",
            type: "text",
            nullable: false,
            defaultValue: "manual");

        migrationBuilder.AddColumn<string>(
            name: "sub_status",
            schema: "public",
            table: "task_status_history",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "assignee_initials",
            schema: "public",
            table: "simulation_tasks",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "assignee_name",
            schema: "public",
            table: "simulation_tasks",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "assignee_persona_id",
            schema: "public",
            table: "simulation_tasks",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "assignee_title",
            schema: "public",
            table: "simulation_tasks",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<bool>(
            name: "is_learner_eligible",
            schema: "public",
            table: "simulation_tasks",
            type: "boolean",
            nullable: false,
            defaultValue: true);

        migrationBuilder.AddColumn<string>(
            name: "owner_kind",
            schema: "public",
            table: "simulation_tasks",
            type: "text",
            nullable: false,
            defaultValue: "learner");

        migrationBuilder.AddColumn<string>(
            name: "script_stage",
            schema: "public",
            table: "simulation_tasks",
            type: "text",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "sub_status",
            schema: "public",
            table: "simulation_tasks",
            type: "text",
            nullable: true);

        migrationBuilder.AddCheckConstraint(
            name: "task_status_history_change_source_check",
            schema: "public",
            table: "task_status_history",
            sql: "change_source IN ('manual', 'claim', 'auto_draft', 'auto_submission', 'auto_pr', 'auto_chat', 'team_script')");

        migrationBuilder.AddCheckConstraint(
            name: "task_status_history_sub_status_check",
            schema: "public",
            table: "task_status_history",
            sql: "sub_status IS NULL OR sub_status IN ('changes_requested', 'blocked')");

        migrationBuilder.AddCheckConstraint(
            name: "simulation_tasks_owner_kind_check",
            schema: "public",
            table: "simulation_tasks",
            sql: "owner_kind IN ('unassigned', 'learner', 'teammate')");

        migrationBuilder.AddCheckConstraint(
            name: "simulation_tasks_sub_status_check",
            schema: "public",
            table: "simulation_tasks",
            sql: "sub_status IS NULL OR sub_status IN ('changes_requested', 'blocked')");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropCheckConstraint(
            name: "task_status_history_change_source_check",
            schema: "public",
            table: "task_status_history");

        migrationBuilder.DropCheckConstraint(
            name: "task_status_history_sub_status_check",
            schema: "public",
            table: "task_status_history");

        migrationBuilder.DropCheckConstraint(
            name: "simulation_tasks_owner_kind_check",
            schema: "public",
            table: "simulation_tasks");

        migrationBuilder.DropCheckConstraint(
            name: "simulation_tasks_sub_status_check",
            schema: "public",
            table: "simulation_tasks");

        migrationBuilder.DropColumn(
            name: "actor_name",
            schema: "public",
            table: "task_status_history");

        migrationBuilder.DropColumn(
            name: "actor_role",
            schema: "public",
            table: "task_status_history");

        migrationBuilder.DropColumn(
            name: "change_source",
            schema: "public",
            table: "task_status_history");

        migrationBuilder.DropColumn(
            name: "sub_status",
            schema: "public",
            table: "task_status_history");

        migrationBuilder.DropColumn(
            name: "assignee_initials",
            schema: "public",
            table: "simulation_tasks");

        migrationBuilder.DropColumn(
            name: "assignee_name",
            schema: "public",
            table: "simulation_tasks");

        migrationBuilder.DropColumn(
            name: "assignee_persona_id",
            schema: "public",
            table: "simulation_tasks");

        migrationBuilder.DropColumn(
            name: "assignee_title",
            schema: "public",
            table: "simulation_tasks");

        migrationBuilder.DropColumn(
            name: "is_learner_eligible",
            schema: "public",
            table: "simulation_tasks");

        migrationBuilder.DropColumn(
            name: "owner_kind",
            schema: "public",
            table: "simulation_tasks");

        migrationBuilder.DropColumn(
            name: "script_stage",
            schema: "public",
            table: "simulation_tasks");

        migrationBuilder.DropColumn(
            name: "sub_status",
            schema: "public",
            table: "simulation_tasks");
    }
}
