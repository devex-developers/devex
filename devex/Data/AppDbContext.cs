using devex.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Npgsql.EntityFrameworkCore.PostgreSQL.Infrastructure;

namespace devex.Data;

public sealed class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options)
{
    public DbSet<DeveloperProfileEntity> DeveloperProfiles => Set<DeveloperProfileEntity>();
    public DbSet<ScenarioEntity> Scenarios => Set<ScenarioEntity>();
    public DbSet<SimulationEnrollmentEntity> SimulationEnrollments => Set<SimulationEnrollmentEntity>();
    public DbSet<WorkspaceCodeDraftEntity> WorkspaceCodeDrafts => Set<WorkspaceCodeDraftEntity>();
    public DbSet<TeamFeedMessageEntity> TeamFeedMessages => Set<TeamFeedMessageEntity>();
    public DbSet<TaskSubmissionEntity> TaskSubmissions => Set<TaskSubmissionEntity>();
    public DbSet<SimulatedPullRequestEntity> SimulatedPullRequests => Set<SimulatedPullRequestEntity>();
    public DbSet<PullRequestCommentEntity> PullRequestComments => Set<PullRequestCommentEntity>();
    public DbSet<SimulationTaskEntity> SimulationTasks => Set<SimulationTaskEntity>();
    public DbSet<TaskStatusHistoryEntity> TaskStatusHistory => Set<TaskStatusHistoryEntity>();

    /// <summary>
    /// Shared Npgsql EF Core options configuration (used by both runtime DI and design-time factory).
    /// </summary>
    public static void ConfigureNpgsql(NpgsqlDbContextOptionsBuilder npgsql)
    {
        npgsql.MapEnum<UserRole>("user_role", "public");
        npgsql.MapEnum<ExperienceLevel>("experience_level", "public");
        npgsql.MapEnum<DifficultyLevel>("difficulty_level", "public");
        npgsql.MapEnum<ScenarioSource>("scenario_source", "public");
        npgsql.MapEnum<EnrollmentStatus>("enrollment_status", "public");
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        base.OnModelCreating(modelBuilder);

        modelBuilder.Entity<NeonAuthUser>(entity =>
        {
            entity.ToTable("user", "neon_auth", t => t.ExcludeFromMigrations());
            entity.HasKey(u => u.Id);
            entity.Property(u => u.Id).HasColumnName("id");
            entity.Property(u => u.Email).HasColumnName("email");
            entity.Property(u => u.Name).HasColumnName("name");
        });

        modelBuilder.Entity<DeveloperProfileEntity>(entity =>
        {
            entity.ToTable("developer_profiles", "public", t =>
            {
                t.HasCheckConstraint(
                    "developer_profiles_username_format",
                    "username IS NULL OR username ~ '^[a-zA-Z0-9_-]{3,30}$'");
            });

            entity.HasKey(e => e.UserId);

            entity.Property(e => e.UserId)
                .HasColumnName("user_id")
                .ValueGeneratedNever();

            entity.Property(e => e.Role)
                .HasColumnName("role")
                .HasDefaultValue(UserRole.Learner);

            entity.Property(e => e.DisplayName)
                .HasColumnName("display_name")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Username)
                .HasColumnName("username")
                .HasColumnType("text");

            entity.Property(e => e.Bio)
                .HasColumnName("bio")
                .HasColumnType("text");

            entity.Property(e => e.ExperienceLevel)
                .HasColumnName("experience_level")
                .HasDefaultValue(ExperienceLevel.Student);

            entity.Property(e => e.SchoolOrOrganization)
                .HasColumnName("school_or_organization")
                .HasColumnType("text");

            entity.Property(e => e.GithubUrl)
                .HasColumnName("github_url")
                .HasColumnType("text");

            entity.Property(e => e.PortfolioUrl)
                .HasColumnName("portfolio_url")
                .HasColumnType("text");

            entity.Property(e => e.Skills)
                .HasColumnName("skills")
                .HasColumnType("text[]")
                .HasDefaultValueSql("ARRAY['C#', '.NET']::text[]");

            entity.Property(e => e.IsActive)
                .HasColumnName("is_active")
                .HasDefaultValue(true);

            entity.Property(e => e.DeactivatedAt)
                .HasColumnName("deactivated_at")
                .HasColumnType("timestamp with time zone");

            entity.Property(e => e.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.Property(e => e.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.HasIndex(e => e.Username)
                .IsUnique()
                .HasDatabaseName("developer_profiles_username_key");

            entity.HasIndex(e => e.Role)
                .HasDatabaseName("idx_developer_profiles_role");

            entity.HasIndex(e => e.IsActive)
                .HasDatabaseName("idx_developer_profiles_is_active");

            entity.HasOne(e => e.AuthUser)
                .WithOne()
                .HasForeignKey<DeveloperProfileEntity>(e => e.UserId)
                .HasConstraintName("developer_profiles_user_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ScenarioEntity>(entity =>
        {
            entity.ToTable("scenarios", "public");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(e => e.Code)
                .HasColumnName("code")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Title)
                .HasColumnName("title")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.RoleTrack)
                .HasColumnName("role_track")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.DifficultyLevel)
                .HasColumnName("difficulty_level")
                .IsRequired();

            entity.Property(e => e.SourceType)
                .HasColumnName("source_type")
                .HasDefaultValue(ScenarioSource.BuiltIn);

            entity.Property(e => e.XpReward)
                .HasColumnName("xp_reward")
                .IsRequired();

            entity.Property(e => e.EstimatedMinutes)
                .HasColumnName("estimated_minutes")
                .IsRequired();

            entity.Property(e => e.RequiredSkills)
                .HasColumnName("required_skills")
                .HasColumnType("text[]")
                .IsRequired();

            entity.Property(e => e.CompanyContext)
                .HasColumnName("company_context")
                .HasColumnType("jsonb")
                .IsRequired();

            entity.Property(e => e.TeamContext)
                .HasColumnName("team_context")
                .HasColumnType("jsonb")
                .IsRequired();

            entity.Property(e => e.ProjectBrief)
                .HasColumnName("project_brief")
                .HasColumnType("jsonb")
                .IsRequired();

            entity.Property(e => e.StarterFiles)
                .HasColumnName("starter_files")
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'[]'::jsonb")
                .IsRequired();

            entity.Property(e => e.IsPublished)
                .HasColumnName("is_published")
                .HasDefaultValue(true);

            entity.Property(e => e.CreatedBy)
                .HasColumnName("created_by");

            entity.Property(e => e.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.Property(e => e.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.HasIndex(e => e.Code)
                .IsUnique()
                .HasDatabaseName("scenarios_code_key");

            entity.HasIndex(e => e.RequiredSkills)
                .HasMethod("gin")
                .HasDatabaseName("idx_scenarios_required_skills");

            entity.HasIndex(e => new { e.DifficultyLevel, e.IsPublished })
                .HasDatabaseName("idx_scenarios_difficulty_published");

            entity.HasOne(e => e.Creator)
                .WithMany()
                .HasForeignKey(e => e.CreatedBy)
                .HasConstraintName("scenarios_created_by_fkey")
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SimulationEnrollmentEntity>(entity =>
        {
            entity.ToTable("simulation_enrollments", "public", t =>
            {
                t.HasCheckConstraint(
                    "simulation_enrollments_elapsed_seconds_non_negative",
                    "elapsed_seconds >= 0");
                t.HasCheckConstraint(
                    "simulation_enrollments_pause_count_non_negative",
                    "pause_count >= 0");
            });

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(e => e.UserId)
                .HasColumnName("user_id")
                .IsRequired();

            entity.Property(e => e.ScenarioId)
                .HasColumnName("scenario_id")
                .IsRequired();

            entity.Property(e => e.Status)
                .HasColumnName("status")
                .HasDefaultValue(EnrollmentStatus.Active);

            entity.Property(e => e.StartedAt)
                .HasColumnName("started_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.Property(e => e.PausedAt)
                .HasColumnName("paused_at")
                .HasColumnType("timestamp with time zone");

            entity.Property(e => e.ResumedAt)
                .HasColumnName("resumed_at")
                .HasColumnType("timestamp with time zone");

            entity.Property(e => e.CompletedAt)
                .HasColumnName("completed_at")
                .HasColumnType("timestamp with time zone");

            entity.Property(e => e.DroppedAt)
                .HasColumnName("dropped_at")
                .HasColumnType("timestamp with time zone");

            entity.Property(e => e.ElapsedSeconds)
                .HasColumnName("elapsed_seconds")
                .HasDefaultValue(0);

            entity.Property(e => e.PauseCount)
                .HasColumnName("pause_count")
                .HasDefaultValue(0);

            entity.Property(e => e.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.Property(e => e.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.HasIndex(e => new { e.UserId, e.ScenarioId })
                .IsUnique()
                .HasDatabaseName("simulation_enrollments_user_scenario_key");

            entity.HasIndex(e => new { e.UserId, e.Status })
                .HasDatabaseName("idx_simulation_enrollments_user_status");

            entity.HasIndex(e => e.ScenarioId)
                .HasDatabaseName("idx_simulation_enrollments_scenario_id");

            entity.HasOne(e => e.AuthUser)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .HasConstraintName("simulation_enrollments_user_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Scenario)
                .WithMany()
                .HasForeignKey(e => e.ScenarioId)
                .HasConstraintName("simulation_enrollments_scenario_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<WorkspaceCodeDraftEntity>(entity =>
        {
            entity.ToTable("workspace_code_drafts", "public");

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(e => e.UserId)
                .HasColumnName("user_id")
                .IsRequired();

            entity.Property(e => e.ScenarioId)
                .HasColumnName("scenario_id")
                .IsRequired();

            entity.Property(e => e.FilePath)
                .HasColumnName("file_path")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.CodeContent)
                .HasColumnName("code_content")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Language)
                .HasColumnName("language")
                .HasColumnType("text")
                .HasDefaultValue("csharp")
                .IsRequired();

            entity.Property(e => e.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.Property(e => e.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.HasIndex(e => new { e.UserId, e.ScenarioId, e.FilePath })
                .IsUnique()
                .HasDatabaseName("workspace_code_drafts_user_scenario_file_key");

            entity.HasIndex(e => e.ScenarioId)
                .HasDatabaseName("idx_workspace_code_drafts_scenario_id");

            entity.HasOne(e => e.AuthUser)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .HasConstraintName("workspace_code_drafts_user_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Scenario)
                .WithMany()
                .HasForeignKey(e => e.ScenarioId)
                .HasConstraintName("workspace_code_drafts_scenario_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TeamFeedMessageEntity>(entity =>
        {
            entity.ToTable("team_feed_messages", "public", t =>
            {
                t.HasCheckConstraint(
                    "team_feed_messages_kind_check",
                    "message_kind IN ('team_update', 'status_report')");
                t.HasCheckConstraint(
                    "team_feed_messages_persona_check",
                    "persona_role IN ('project_manager', 'tech_lead', 'qa_tester', 'teammate', 'learner')");
                t.HasCheckConstraint(
                    "team_feed_messages_status_badge_check",
                    "status_badge IS NULL OR status_badge IN ('on_track', 'blocked', 'ready_for_review')");
            });

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(e => e.UserId)
                .HasColumnName("user_id")
                .IsRequired();

            entity.Property(e => e.ScenarioId)
                .HasColumnName("scenario_id")
                .IsRequired();

            entity.Property(e => e.EnrollmentId)
                .HasColumnName("enrollment_id")
                .IsRequired();

            entity.Property(e => e.MessageKind)
                .HasColumnName("message_kind")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.PersonaRole)
                .HasColumnName("persona_role")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.AuthorName)
                .HasColumnName("author_name")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.AuthorTitle)
                .HasColumnName("author_title")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.TriggerType)
                .HasColumnName("trigger_type")
                .HasColumnType("text");

            entity.Property(e => e.DedupeKey)
                .HasColumnName("dedupe_key")
                .HasColumnType("text");

            entity.Property(e => e.StatusBadge)
                .HasColumnName("status_badge")
                .HasColumnType("text");

            entity.Property(e => e.Body)
                .HasColumnName("body")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Blockers)
                .HasColumnName("blockers")
                .HasColumnType("text");

            entity.Property(e => e.MetadataJson)
                .HasColumnName("metadata_json")
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'{}'::jsonb")
                .IsRequired();

            entity.Property(e => e.IsRead)
                .HasColumnName("is_read")
                .HasDefaultValue(false);

            entity.Property(e => e.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.Property(e => e.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.HasIndex(e => new { e.EnrollmentId, e.DedupeKey })
                .IsUnique()
                .HasFilter("dedupe_key IS NOT NULL")
                .HasDatabaseName("team_feed_messages_enrollment_dedupe_key");

            entity.HasIndex(e => new { e.EnrollmentId, e.CreatedAt })
                .HasDatabaseName("idx_team_feed_messages_enrollment_created");

            entity.HasIndex(e => new { e.UserId, e.IsRead })
                .HasFilter("is_read = FALSE")
                .HasDatabaseName("idx_team_feed_messages_user_unread");

            entity.HasOne(e => e.AuthUser)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .HasConstraintName("team_feed_messages_user_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Scenario)
                .WithMany()
                .HasForeignKey(e => e.ScenarioId)
                .HasConstraintName("team_feed_messages_scenario_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Enrollment)
                .WithMany()
                .HasForeignKey(e => e.EnrollmentId)
                .HasConstraintName("team_feed_messages_enrollment_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskSubmissionEntity>(entity =>
        {
            entity.ToTable("task_submissions", "public", t =>
            {
                t.HasCheckConstraint(
                    "task_submissions_attempt_positive",
                    "attempt_number >= 1");
                t.HasCheckConstraint(
                    "task_submissions_score_range",
                    "score >= 0 AND score <= 100");
                t.HasCheckConstraint(
                    "task_submissions_status_check",
                    "status IN ('passed', 'needs_revision', 'compile_error', 'runtime_error')");
                t.HasCheckConstraint(
                    "task_submissions_tests_non_negative",
                    "passed_tests >= 0 AND total_tests >= 0 AND passed_tests <= total_tests");
            });

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(e => e.UserId)
                .HasColumnName("user_id")
                .IsRequired();

            entity.Property(e => e.ScenarioId)
                .HasColumnName("scenario_id")
                .IsRequired();

            entity.Property(e => e.EnrollmentId)
                .HasColumnName("enrollment_id");

            entity.Property(e => e.AttemptNumber)
                .HasColumnName("attempt_number")
                .IsRequired();

            entity.Property(e => e.ParentSubmissionId)
                .HasColumnName("parent_submission_id");

            entity.Property(e => e.RevisionNote)
                .HasColumnName("revision_note")
                .HasColumnType("text");

            entity.Property(e => e.Status)
                .HasColumnName("status")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Score)
                .HasColumnName("score")
                .IsRequired();

            entity.Property(e => e.Rating)
                .HasColumnName("rating")
                .HasColumnType("text")
                .IsRequired();

            entity.Property(e => e.Compiled)
                .HasColumnName("compiled")
                .HasDefaultValue(false);

            entity.Property(e => e.TimedOut)
                .HasColumnName("timed_out")
                .HasDefaultValue(false);

            entity.Property(e => e.MemoryExceeded)
                .HasColumnName("memory_exceeded")
                .HasDefaultValue(false);

            entity.Property(e => e.PassedTests)
                .HasColumnName("passed_tests")
                .HasDefaultValue(0);

            entity.Property(e => e.TotalTests)
                .HasColumnName("total_tests")
                .HasDefaultValue(0);

            entity.Property(e => e.CompileMs)
                .HasColumnName("compile_ms")
                .HasDefaultValue(0L);

            entity.Property(e => e.ExecutionMs)
                .HasColumnName("execution_ms")
                .HasDefaultValue(0L);

            entity.Property(e => e.CodeSnapshotJson)
                .HasColumnName("code_snapshot_json")
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'[]'::jsonb")
                .IsRequired();

            entity.Property(e => e.FeedbackJson)
                .HasColumnName("feedback_json")
                .HasColumnType("jsonb")
                .HasDefaultValueSql("'{}'::jsonb")
                .IsRequired();

            entity.Property(e => e.CreatedAt)
                .HasColumnName("created_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.Property(e => e.UpdatedAt)
                .HasColumnName("updated_at")
                .HasColumnType("timestamp with time zone")
                .HasDefaultValueSql("NOW()");

            entity.HasIndex(e => new { e.UserId, e.ScenarioId, e.AttemptNumber })
                .IsUnique()
                .HasDatabaseName("task_submissions_user_scenario_attempt_key");

            entity.HasIndex(e => new { e.UserId, e.ScenarioId, e.CreatedAt })
                .HasDatabaseName("idx_task_submissions_user_scenario_created");

            entity.HasIndex(e => e.ScenarioId)
                .HasDatabaseName("idx_task_submissions_scenario_id");

            entity.HasOne(e => e.AuthUser)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .HasConstraintName("task_submissions_user_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Scenario)
                .WithMany()
                .HasForeignKey(e => e.ScenarioId)
                .HasConstraintName("task_submissions_scenario_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Enrollment)
                .WithMany()
                .HasForeignKey(e => e.EnrollmentId)
                .HasConstraintName("task_submissions_enrollment_id_fkey")
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.ParentSubmission)
                .WithMany()
                .HasForeignKey(e => e.ParentSubmissionId)
                .HasConstraintName("task_submissions_parent_submission_id_fkey")
                .OnDelete(DeleteBehavior.SetNull);
        });

        modelBuilder.Entity<SimulatedPullRequestEntity>(entity =>
        {
            entity.ToTable("simulated_pull_requests", "public", t =>
            {
                t.HasCheckConstraint(
                    "simulated_pull_requests_status_check",
                    "status IN ('changes_requested', 'approved', 'merged')");
                t.HasCheckConstraint(
                    "simulated_pull_requests_push_count_positive",
                    "push_count >= 1");
            });

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.ScenarioId).HasColumnName("scenario_id").IsRequired();
            entity.Property(e => e.EnrollmentId).HasColumnName("enrollment_id");
            entity.Property(e => e.HeadSubmissionId).HasColumnName("head_submission_id").IsRequired();
            entity.Property(e => e.PrNumber).HasColumnName("pr_number").HasDefaultValue(1);
            entity.Property(e => e.SourceBranch).HasColumnName("source_branch").HasColumnType("text").IsRequired();
            entity.Property(e => e.TargetBranch).HasColumnName("target_branch").HasColumnType("text").HasDefaultValue("main").IsRequired();
            entity.Property(e => e.Title).HasColumnName("title").HasColumnType("text").IsRequired();
            entity.Property(e => e.Description).HasColumnName("description").HasColumnType("text");
            entity.Property(e => e.Status).HasColumnName("status").HasColumnType("text").IsRequired();
            entity.Property(e => e.PushCount).HasColumnName("push_count").HasDefaultValue(1);
            entity.Property(e => e.MergedAt).HasColumnName("merged_at").HasColumnType("timestamp with time zone");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("NOW()");

            entity.HasIndex(e => new { e.UserId, e.ScenarioId })
                .IsUnique()
                .HasDatabaseName("simulated_pull_requests_user_scenario_key");

            entity.HasIndex(e => e.ScenarioId)
                .HasDatabaseName("idx_simulated_pull_requests_scenario_id");

            entity.HasOne(e => e.AuthUser)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .HasConstraintName("simulated_pull_requests_user_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Scenario)
                .WithMany()
                .HasForeignKey(e => e.ScenarioId)
                .HasConstraintName("simulated_pull_requests_scenario_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Enrollment)
                .WithMany()
                .HasForeignKey(e => e.EnrollmentId)
                .HasConstraintName("simulated_pull_requests_enrollment_id_fkey")
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.HeadSubmission)
                .WithMany()
                .HasForeignKey(e => e.HeadSubmissionId)
                .HasConstraintName("simulated_pull_requests_head_submission_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<PullRequestCommentEntity>(entity =>
        {
            entity.ToTable("pull_request_comments", "public", t =>
            {
                t.HasCheckConstraint(
                    "pull_request_comments_kind_check",
                    "comment_kind IN ('review_summary', 'inline', 'reply')");
                t.HasCheckConstraint(
                    "pull_request_comments_author_role_check",
                    "author_role IN ('tech_lead', 'qa_tester', 'project_manager', 'teammate', 'learner')");
                t.HasCheckConstraint(
                    "pull_request_comments_verdict_check",
                    "verdict IS NULL OR verdict IN ('approved', 'changes_requested', 'commented')");
                t.HasCheckConstraint(
                    "pull_request_comments_severity_check",
                    "severity IS NULL OR severity IN ('blocking', 'suggestion', 'praise')");
            });

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(e => e.PullRequestId).HasColumnName("pull_request_id").IsRequired();
            entity.Property(e => e.SubmissionId).HasColumnName("submission_id");
            entity.Property(e => e.ParentCommentId).HasColumnName("parent_comment_id");
            entity.Property(e => e.AuthorRole).HasColumnName("author_role").HasColumnType("text").IsRequired();
            entity.Property(e => e.AuthorName).HasColumnName("author_name").HasColumnType("text").IsRequired();
            entity.Property(e => e.AuthorTitle).HasColumnName("author_title").HasColumnType("text").IsRequired();
            entity.Property(e => e.CommentKind).HasColumnName("comment_kind").HasColumnType("text").IsRequired();
            entity.Property(e => e.Verdict).HasColumnName("verdict").HasColumnType("text");
            entity.Property(e => e.Severity).HasColumnName("severity").HasColumnType("text");
            entity.Property(e => e.FilePath).HasColumnName("file_path").HasColumnType("text");
            entity.Property(e => e.LineNumber).HasColumnName("line_number");
            entity.Property(e => e.CodeSnippet).HasColumnName("code_snippet").HasColumnType("text");
            entity.Property(e => e.Body).HasColumnName("body").HasColumnType("text").IsRequired();
            entity.Property(e => e.IsResolved).HasColumnName("is_resolved").HasDefaultValue(false);
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("NOW()");

            entity.HasIndex(e => new { e.PullRequestId, e.CreatedAt })
                .HasDatabaseName("idx_pull_request_comments_pr_created");

            entity.HasOne(e => e.PullRequest)
                .WithMany()
                .HasForeignKey(e => e.PullRequestId)
                .HasConstraintName("pull_request_comments_pull_request_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Submission)
                .WithMany()
                .HasForeignKey(e => e.SubmissionId)
                .HasConstraintName("pull_request_comments_submission_id_fkey")
                .OnDelete(DeleteBehavior.SetNull);

            entity.HasOne(e => e.ParentComment)
                .WithMany()
                .HasForeignKey(e => e.ParentCommentId)
                .HasConstraintName("pull_request_comments_parent_comment_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SimulationTaskEntity>(entity =>
        {
            entity.ToTable("simulation_tasks", "public", t =>
            {
                t.HasCheckConstraint(
                    "simulation_tasks_status_check",
                    "status IN ('todo', 'in_progress', 'in_review', 'done')");
                t.HasCheckConstraint(
                    "simulation_tasks_sub_status_check",
                    "sub_status IS NULL OR sub_status IN ('changes_requested', 'blocked')");
                t.HasCheckConstraint(
                    "simulation_tasks_owner_kind_check",
                    "owner_kind IN ('unassigned', 'learner', 'teammate')");
            });

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(e => e.EnrollmentId).HasColumnName("enrollment_id").IsRequired();
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.ScenarioId).HasColumnName("scenario_id").IsRequired();
            entity.Property(e => e.RequirementId).HasColumnName("requirement_id").HasColumnType("text").IsRequired();
            entity.Property(e => e.TaskKey).HasColumnName("task_key").HasColumnType("text").IsRequired();
            entity.Property(e => e.Title).HasColumnName("title").HasColumnType("text").IsRequired();
            entity.Property(e => e.Description).HasColumnName("description").HasColumnType("text").IsRequired();
            entity.Property(e => e.AcceptanceCriteria).HasColumnName("acceptance_criteria").HasColumnType("jsonb").HasDefaultValueSql("'[]'::jsonb").IsRequired();
            entity.Property(e => e.Status).HasColumnName("status").HasColumnType("text").HasDefaultValue("todo").IsRequired();
            entity.Property(e => e.SubStatus).HasColumnName("sub_status").HasColumnType("text");
            entity.Property(e => e.OwnerKind).HasColumnName("owner_kind").HasColumnType("text").HasDefaultValue("learner").IsRequired();
            entity.Property(e => e.IsLearnerEligible).HasColumnName("is_learner_eligible").HasDefaultValue(true).IsRequired();
            entity.Property(e => e.AssigneePersonaId).HasColumnName("assignee_persona_id").HasColumnType("text");
            entity.Property(e => e.AssigneeName).HasColumnName("assignee_name").HasColumnType("text");
            entity.Property(e => e.AssigneeTitle).HasColumnName("assignee_title").HasColumnType("text");
            entity.Property(e => e.AssigneeInitials).HasColumnName("assignee_initials").HasColumnType("text");
            entity.Property(e => e.ScriptStage).HasColumnName("script_stage").HasColumnType("text");
            entity.Property(e => e.SortOrder).HasColumnName("sort_order").HasDefaultValue(0);
            entity.Property(e => e.DueAt).HasColumnName("due_at").HasColumnType("timestamp with time zone").IsRequired();
            entity.Property(e => e.AssignedAt).HasColumnName("assigned_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("NOW()");
            entity.Property(e => e.StatusChangedAt).HasColumnName("status_changed_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("NOW()");
            entity.Property(e => e.CompletedAt).HasColumnName("completed_at").HasColumnType("timestamp with time zone");
            entity.Property(e => e.CreatedAt).HasColumnName("created_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("NOW()");
            entity.Property(e => e.UpdatedAt).HasColumnName("updated_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("NOW()");

            entity.HasIndex(e => new { e.EnrollmentId, e.RequirementId })
                .IsUnique()
                .HasDatabaseName("simulation_tasks_enrollment_requirement_key");

            entity.HasIndex(e => new { e.UserId, e.ScenarioId, e.SortOrder })
                .HasDatabaseName("idx_simulation_tasks_user_scenario_sort");

            entity.HasIndex(e => new { e.EnrollmentId, e.Status })
                .HasDatabaseName("idx_simulation_tasks_enrollment_status");

            entity.HasOne(e => e.Enrollment)
                .WithMany()
                .HasForeignKey(e => e.EnrollmentId)
                .HasConstraintName("simulation_tasks_enrollment_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.AuthUser)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .HasConstraintName("simulation_tasks_user_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.Scenario)
                .WithMany()
                .HasForeignKey(e => e.ScenarioId)
                .HasConstraintName("simulation_tasks_scenario_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TaskStatusHistoryEntity>(entity =>
        {
            entity.ToTable("task_status_history", "public", t =>
            {
                t.HasCheckConstraint(
                    "task_status_history_from_status_check",
                    "from_status IS NULL OR from_status IN ('todo', 'in_progress', 'in_review', 'done')");
                t.HasCheckConstraint(
                    "task_status_history_to_status_check",
                    "to_status IN ('todo', 'in_progress', 'in_review', 'done')");
                t.HasCheckConstraint(
                    "task_status_history_sub_status_check",
                    "sub_status IS NULL OR sub_status IN ('changes_requested', 'blocked')");
                t.HasCheckConstraint(
                    "task_status_history_change_source_check",
                    "change_source IN ('manual', 'claim', 'auto_draft', 'auto_submission', 'auto_pr', 'auto_chat', 'team_script')");
            });

            entity.HasKey(e => e.Id);

            entity.Property(e => e.Id)
                .HasColumnName("id")
                .HasDefaultValueSql("gen_random_uuid()");

            entity.Property(e => e.TaskId).HasColumnName("task_id").IsRequired();
            entity.Property(e => e.UserId).HasColumnName("user_id").IsRequired();
            entity.Property(e => e.FromStatus).HasColumnName("from_status").HasColumnType("text");
            entity.Property(e => e.ToStatus).HasColumnName("to_status").HasColumnType("text").IsRequired();
            entity.Property(e => e.SubStatus).HasColumnName("sub_status").HasColumnType("text");
            entity.Property(e => e.ChangeSource).HasColumnName("change_source").HasColumnType("text").HasDefaultValue("manual").IsRequired();
            entity.Property(e => e.ActorName).HasColumnName("actor_name").HasColumnType("text");
            entity.Property(e => e.ActorRole).HasColumnName("actor_role").HasColumnType("text");
            entity.Property(e => e.ChangedAt).HasColumnName("changed_at").HasColumnType("timestamp with time zone").HasDefaultValueSql("NOW()");
            entity.Property(e => e.Note).HasColumnName("note").HasColumnType("text");

            entity.HasIndex(e => new { e.TaskId, e.ChangedAt })
                .HasDatabaseName("idx_task_status_history_task_changed");

            entity.HasOne(e => e.Task)
                .WithMany()
                .HasForeignKey(e => e.TaskId)
                .HasConstraintName("task_status_history_task_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);

            entity.HasOne(e => e.AuthUser)
                .WithMany()
                .HasForeignKey(e => e.UserId)
                .HasConstraintName("task_status_history_user_id_fkey")
                .OnDelete(DeleteBehavior.Cascade);
        });
    }
}
