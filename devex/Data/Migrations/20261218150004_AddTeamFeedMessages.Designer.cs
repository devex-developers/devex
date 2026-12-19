using System;
using System.Collections.Generic;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;
using devex.Data;
using devex.Data.Entities;

#nullable disable

namespace devex.Data.Migrations;

[DbContext(typeof(AppDbContext))]
[Migration("20261218150004_AddTeamFeedMessages")]
partial class _20261218150004_AddTeamFeedMessages
{
    /// <inheritdoc />
    protected override void BuildTargetModel(ModelBuilder modelBuilder)
    {
#pragma warning disable 612, 618
        modelBuilder
            .HasAnnotation("ProductVersion", "11.0.0")
            .HasAnnotation("Relational:MaxIdentifierLength", 63);

        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "public", "difficulty_level", new[] { "advanced", "beginner", "intermediate" });
        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "public", "enrollment_status", new[] { "active", "completed", "dropped", "paused" });
        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "public", "experience_level", new[] { "career_shifter", "fresh_graduate", "junior_developer", "student" });
        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "public", "scenario_source", new[] { "built_in", "community" });
        NpgsqlModelBuilderExtensions.HasPostgresEnum(modelBuilder, "public", "user_role", new[] { "admin", "content_creator", "learner" });
        NpgsqlModelBuilderExtensions.UseIdentityByDefaultColumns(modelBuilder);

        modelBuilder.Entity("devex.Data.Entities.DeveloperProfileEntity", b =>
            {
                b.Property<Guid>("UserId")
                    .HasColumnType("uuid")
                    .HasColumnName("user_id");

                b.Property<string>("Bio")
                    .HasColumnType("text")
                    .HasColumnName("bio");

                b.Property<DateTimeOffset>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<DateTimeOffset?>("DeactivatedAt")
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("deactivated_at");

                b.Property<string>("DisplayName")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("display_name");

                b.Property<ExperienceLevel>("ExperienceLevel")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("public.experience_level")
                    .HasDefaultValue(ExperienceLevel.Student)
                    .HasColumnName("experience_level");

                b.Property<string>("GithubUrl")
                    .HasColumnType("text")
                    .HasColumnName("github_url");

                b.Property<bool>("IsActive")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("boolean")
                    .HasDefaultValue(true)
                    .HasColumnName("is_active");

                b.Property<string>("PortfolioUrl")
                    .HasColumnType("text")
                    .HasColumnName("portfolio_url");

                b.Property<UserRole>("Role")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("public.user_role")
                    .HasDefaultValue(UserRole.Learner)
                    .HasColumnName("role");

                b.Property<string>("SchoolOrOrganization")
                    .HasColumnType("text")
                    .HasColumnName("school_or_organization");

                b.Property<List<string>>("Skills")
                    .IsRequired()
                    .ValueGeneratedOnAdd()
                    .HasColumnType("text[]")
                    .HasColumnName("skills")
                    .HasDefaultValueSql("ARRAY['C#', '.NET']::text[]");

                b.Property<DateTimeOffset>("UpdatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("updated_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<string>("Username")
                    .HasColumnType("text")
                    .HasColumnName("username");

                b.HasKey("UserId");

                b.HasIndex("IsActive")
                    .HasDatabaseName("idx_developer_profiles_is_active");

                b.HasIndex("Role")
                    .HasDatabaseName("idx_developer_profiles_role");

                b.HasIndex("Username")
                    .IsUnique()
                    .HasDatabaseName("developer_profiles_username_key");

                b.ToTable("developer_profiles", "public", t =>
                    {
                        t.HasCheckConstraint("developer_profiles_username_format", "username IS NULL OR username ~ '^[a-zA-Z0-9_-]{3,30}$'");
                    });
            });

        modelBuilder.Entity("devex.Data.Entities.NeonAuthUser", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id");

                b.HasKey("Id");

                b.ToTable("user", "neon_auth", t =>
                    {
                        t.ExcludeFromMigrations();
                    });
            });

        modelBuilder.Entity("devex.Data.Entities.ScenarioEntity", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("gen_random_uuid()");

                b.Property<string>("Code")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("code");

                b.Property<string>("CompanyContext")
                    .IsRequired()
                    .HasColumnType("jsonb")
                    .HasColumnName("company_context");

                b.Property<DateTimeOffset>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<Guid?>("CreatedBy")
                    .HasColumnType("uuid")
                    .HasColumnName("created_by");

                b.Property<DifficultyLevel>("DifficultyLevel")
                    .HasColumnType("public.difficulty_level")
                    .HasColumnName("difficulty_level");

                b.Property<int>("EstimatedMinutes")
                    .HasColumnType("integer")
                    .HasColumnName("estimated_minutes");

                b.Property<bool>("IsPublished")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("boolean")
                    .HasDefaultValue(true)
                    .HasColumnName("is_published");

                b.Property<string>("ProjectBrief")
                    .IsRequired()
                    .HasColumnType("jsonb")
                    .HasColumnName("project_brief");

                b.Property<List<string>>("RequiredSkills")
                    .IsRequired()
                    .HasColumnType("text[]")
                    .HasColumnName("required_skills");

                b.Property<string>("RoleTrack")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("role_track");

                b.Property<ScenarioSource>("SourceType")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("public.scenario_source")
                    .HasDefaultValue(ScenarioSource.BuiltIn)
                    .HasColumnName("source_type");

                b.Property<string>("StarterFiles")
                    .IsRequired()
                    .ValueGeneratedOnAdd()
                    .HasColumnType("jsonb")
                    .HasColumnName("starter_files")
                    .HasDefaultValueSql("'[]'::jsonb");

                b.Property<string>("TeamContext")
                    .IsRequired()
                    .HasColumnType("jsonb")
                    .HasColumnName("team_context");

                b.Property<string>("Title")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("title");

                b.Property<DateTimeOffset>("UpdatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("updated_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<int>("XpReward")
                    .HasColumnType("integer")
                    .HasColumnName("xp_reward");

                b.HasKey("Id");

                b.HasIndex("Code")
                    .IsUnique()
                    .HasDatabaseName("scenarios_code_key");

                b.HasIndex("CreatedBy");

                var index = b.HasIndex("RequiredSkills")
                    .HasDatabaseName("idx_scenarios_required_skills");

                NpgsqlIndexBuilderExtensions.HasMethod(index, "gin");

                b.HasIndex("DifficultyLevel", "IsPublished")
                    .HasDatabaseName("idx_scenarios_difficulty_published");

                b.ToTable("scenarios", "public");
            });

        modelBuilder.Entity("devex.Data.Entities.SimulationEnrollmentEntity", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("gen_random_uuid()");

                b.Property<DateTimeOffset?>("CompletedAt")
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("completed_at");

                b.Property<DateTimeOffset>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<DateTimeOffset?>("DroppedAt")
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("dropped_at");

                b.Property<int>("ElapsedSeconds")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("integer")
                    .HasDefaultValue(0)
                    .HasColumnName("elapsed_seconds");

                b.Property<int>("PauseCount")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("integer")
                    .HasDefaultValue(0)
                    .HasColumnName("pause_count");

                b.Property<DateTimeOffset?>("PausedAt")
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("paused_at");

                b.Property<DateTimeOffset?>("ResumedAt")
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("resumed_at");

                b.Property<Guid>("ScenarioId")
                    .HasColumnType("uuid")
                    .HasColumnName("scenario_id");

                b.Property<DateTimeOffset>("StartedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("started_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<EnrollmentStatus>("Status")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("public.enrollment_status")
                    .HasDefaultValue(EnrollmentStatus.Active)
                    .HasColumnName("status");

                b.Property<DateTimeOffset>("UpdatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("updated_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<Guid>("UserId")
                    .HasColumnType("uuid")
                    .HasColumnName("user_id");

                b.HasKey("Id");

                b.HasIndex("ScenarioId")
                    .HasDatabaseName("idx_simulation_enrollments_scenario_id");

                b.HasIndex("UserId", "ScenarioId")
                    .IsUnique()
                    .HasDatabaseName("simulation_enrollments_user_scenario_key");

                b.HasIndex("UserId", "Status")
                    .HasDatabaseName("idx_simulation_enrollments_user_status");

                b.ToTable("simulation_enrollments", "public", t =>
                    {
                        t.HasCheckConstraint("simulation_enrollments_elapsed_seconds_non_negative", "elapsed_seconds >= 0");

                        t.HasCheckConstraint("simulation_enrollments_pause_count_non_negative", "pause_count >= 0");
                    });
            });

        modelBuilder.Entity("devex.Data.Entities.TeamFeedMessageEntity", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("gen_random_uuid()");

                b.Property<string>("AuthorName")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("author_name");

                b.Property<string>("AuthorTitle")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("author_title");

                b.Property<string>("Blockers")
                    .HasColumnType("text")
                    .HasColumnName("blockers");

                b.Property<string>("Body")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("body");

                b.Property<DateTimeOffset>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<string>("DedupeKey")
                    .HasColumnType("text")
                    .HasColumnName("dedupe_key");

                b.Property<Guid>("EnrollmentId")
                    .HasColumnType("uuid")
                    .HasColumnName("enrollment_id");

                b.Property<bool>("IsRead")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("boolean")
                    .HasDefaultValue(false)
                    .HasColumnName("is_read");

                b.Property<string>("MessageKind")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("message_kind");

                b.Property<string>("MetadataJson")
                    .IsRequired()
                    .ValueGeneratedOnAdd()
                    .HasColumnType("jsonb")
                    .HasColumnName("metadata_json")
                    .HasDefaultValueSql("'{}'::jsonb");

                b.Property<string>("PersonaRole")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("persona_role");

                b.Property<Guid>("ScenarioId")
                    .HasColumnType("uuid")
                    .HasColumnName("scenario_id");

                b.Property<string>("StatusBadge")
                    .HasColumnType("text")
                    .HasColumnName("status_badge");

                b.Property<string>("TriggerType")
                    .HasColumnType("text")
                    .HasColumnName("trigger_type");

                b.Property<DateTimeOffset>("UpdatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("updated_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<Guid>("UserId")
                    .HasColumnType("uuid")
                    .HasColumnName("user_id");

                b.HasKey("Id");

                b.HasIndex("ScenarioId");

                b.HasIndex("EnrollmentId", "CreatedAt")
                    .HasDatabaseName("idx_team_feed_messages_enrollment_created");

                b.HasIndex("EnrollmentId", "DedupeKey")
                    .IsUnique()
                    .HasDatabaseName("team_feed_messages_enrollment_dedupe_key")
                    .HasFilter("dedupe_key IS NOT NULL");

                b.HasIndex("UserId", "IsRead")
                    .HasDatabaseName("idx_team_feed_messages_user_unread")
                    .HasFilter("is_read = FALSE");

                b.ToTable("team_feed_messages", "public", t =>
                    {
                        t.HasCheckConstraint("team_feed_messages_kind_check", "message_kind IN ('team_update', 'status_report')");

                        t.HasCheckConstraint("team_feed_messages_persona_check", "persona_role IN ('project_manager', 'tech_lead', 'qa_tester', 'learner')");

                        t.HasCheckConstraint("team_feed_messages_status_badge_check", "status_badge IS NULL OR status_badge IN ('on_track', 'blocked', 'ready_for_review')");
                    });
            });

        modelBuilder.Entity("devex.Data.Entities.WorkspaceCodeDraftEntity", b =>
            {
                b.Property<Guid>("Id")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("uuid")
                    .HasColumnName("id")
                    .HasDefaultValueSql("gen_random_uuid()");

                b.Property<string>("CodeContent")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("code_content");

                b.Property<DateTimeOffset>("CreatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("created_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<string>("FilePath")
                    .IsRequired()
                    .HasColumnType("text")
                    .HasColumnName("file_path");

                b.Property<string>("Language")
                    .IsRequired()
                    .ValueGeneratedOnAdd()
                    .HasColumnType("text")
                    .HasDefaultValue("csharp")
                    .HasColumnName("language");

                b.Property<Guid>("ScenarioId")
                    .HasColumnType("uuid")
                    .HasColumnName("scenario_id");

                b.Property<DateTimeOffset>("UpdatedAt")
                    .ValueGeneratedOnAdd()
                    .HasColumnType("timestamp with time zone")
                    .HasColumnName("updated_at")
                    .HasDefaultValueSql("NOW()");

                b.Property<Guid>("UserId")
                    .HasColumnType("uuid")
                    .HasColumnName("user_id");

                b.HasKey("Id");

                b.HasIndex("ScenarioId")
                    .HasDatabaseName("idx_workspace_code_drafts_scenario_id");

                b.HasIndex("UserId", "ScenarioId", "FilePath")
                    .IsUnique()
                    .HasDatabaseName("workspace_code_drafts_user_scenario_file_key");

                b.ToTable("workspace_code_drafts", "public");
            });

        modelBuilder.Entity("devex.Data.Entities.DeveloperProfileEntity", b =>
            {
                b.HasOne("devex.Data.Entities.NeonAuthUser", "AuthUser")
                    .WithOne()
                    .HasForeignKey("devex.Data.Entities.DeveloperProfileEntity", "UserId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("developer_profiles_user_id_fkey");

                b.Navigation("AuthUser");
            });

        modelBuilder.Entity("devex.Data.Entities.ScenarioEntity", b =>
            {
                b.HasOne("devex.Data.Entities.NeonAuthUser", "Creator")
                    .WithMany()
                    .HasForeignKey("CreatedBy")
                    .OnDelete(DeleteBehavior.SetNull)
                    .HasConstraintName("scenarios_created_by_fkey");

                b.Navigation("Creator");
            });

        modelBuilder.Entity("devex.Data.Entities.SimulationEnrollmentEntity", b =>
            {
                b.HasOne("devex.Data.Entities.ScenarioEntity", "Scenario")
                    .WithMany()
                    .HasForeignKey("ScenarioId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("simulation_enrollments_scenario_id_fkey");

                b.HasOne("devex.Data.Entities.NeonAuthUser", "AuthUser")
                    .WithMany()
                    .HasForeignKey("UserId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("simulation_enrollments_user_id_fkey");

                b.Navigation("AuthUser");

                b.Navigation("Scenario");
            });

        modelBuilder.Entity("devex.Data.Entities.TeamFeedMessageEntity", b =>
            {
                b.HasOne("devex.Data.Entities.SimulationEnrollmentEntity", "Enrollment")
                    .WithMany()
                    .HasForeignKey("EnrollmentId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("team_feed_messages_enrollment_id_fkey");

                b.HasOne("devex.Data.Entities.ScenarioEntity", "Scenario")
                    .WithMany()
                    .HasForeignKey("ScenarioId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("team_feed_messages_scenario_id_fkey");

                b.HasOne("devex.Data.Entities.NeonAuthUser", "AuthUser")
                    .WithMany()
                    .HasForeignKey("UserId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("team_feed_messages_user_id_fkey");

                b.Navigation("AuthUser");

                b.Navigation("Enrollment");

                b.Navigation("Scenario");
            });

        modelBuilder.Entity("devex.Data.Entities.WorkspaceCodeDraftEntity", b =>
            {
                b.HasOne("devex.Data.Entities.ScenarioEntity", "Scenario")
                    .WithMany()
                    .HasForeignKey("ScenarioId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("workspace_code_drafts_scenario_id_fkey");

                b.HasOne("devex.Data.Entities.NeonAuthUser", "AuthUser")
                    .WithMany()
                    .HasForeignKey("UserId")
                    .OnDelete(DeleteBehavior.Cascade)
                    .IsRequired()
                    .HasConstraintName("workspace_code_drafts_user_id_fkey");

                b.Navigation("AuthUser");

                b.Navigation("Scenario");
            });
#pragma warning restore 612, 618
    }
}
