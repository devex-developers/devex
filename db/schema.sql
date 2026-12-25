-- DevEx: Software Development Work Simulation Platform
-- Account & Developer Profile Schema (FR-01, FR-03, FR-37, FR-38)
--
-- Prerequisites:
--   Neon Auth must be enabled on your Neon branch so the `neon_auth."user"` table exists.
--   Run this script against your Neon database (e.g. via Neon SQL Editor or `psql "$DATABASE_URL" -f db/schema.sql`).

DO $$
BEGIN
  IF NOT EXISTS (SELECT 1 FROM pg_type WHERE typname = 'user_role') THEN
    CREATE TYPE public.user_role AS ENUM ('learner', 'content_creator', 'admin');
  END IF;

  IF NOT EXISTS (SELECT 1 FROM pg_type WHERE typname = 'experience_level') THEN
    CREATE TYPE public.experience_level AS ENUM (
      'student',
      'fresh_graduate',
      'career_shifter',
      'junior_developer'
    );
  END IF;

  IF NOT EXISTS (SELECT 1 FROM pg_type WHERE typname = 'difficulty_level') THEN
    CREATE TYPE public.difficulty_level AS ENUM (
      'beginner',
      'intermediate',
      'advanced'
    );
  END IF

  
  IF NOT EXISTS (SELECT 1 FROM pg_type WHERE typname = 'scenario_source') THEN
    CREATE TYPE public.scenario_source AS ENUM (
      'built_in',
      'community'
    );
  END IF;

  IF NOT EXISTS (SELECT 1 FROM pg_type WHERE typname = 'enrollment_status') THEN
    CREATE TYPE public.enrollment_status AS ENUM (
      'active',
      'paused',
      'completed',
      'dropped'
    );
  END IF;
END
$$;

CREATE TABLE IF NOT EXISTS public.developer_profiles (
  user_id UUID PRIMARY KEY REFERENCES neon_auth."user"(id) ON DELETE CASCADE,
  role public.user_role NOT NULL DEFAULT 'learner',
  display_name TEXT NOT NULL,
  username TEXT UNIQUE,
  bio TEXT,
  experience_level public.experience_level NOT NULL DEFAULT 'student',
  school_or_organization TEXT,
  github_url TEXT,
  portfolio_url TEXT,
  skills TEXT[] NOT NULL DEFAULT ARRAY['C#', '.NET']::TEXT[],
  is_active BOOLEAN NOT NULL DEFAULT TRUE,
  deactivated_at TIMESTAMPTZ,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  CONSTRAINT developer_profiles_username_format CHECK (
    username IS NULL OR username ~ '^[a-zA-Z0-9_-]{3,30}$'
  )
);


CREATE INDEX IF NOT EXISTS idx_developer_profiles_role
  ON public.developer_profiles (role);

CREATE INDEX IF NOT EXISTS idx_developer_profiles_is_active
  ON public.developer_profiles (is_active);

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

CREATE TABLE IF NOT EXISTS public.scenarios (
  id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
  code TEXT UNIQUE NOT NULL,
  title TEXT NOT NULL,
  role_track TEXT NOT NULL,
  difficulty_level public.difficulty_level NOT NULL,
  source_type public.scenario_source NOT NULL DEFAULT 'built_in',
  xp_reward INTEGER NOT NULL,
  estimated_minutes INTEGER NOT NULL,
  required_skills TEXT[] NOT NULL,
  company_context JSONB NOT NULL,
  team_context JSONB NOT NULL,
  project_brief JSONB NOT NULL,
  starter_files JSONB NOT NULL DEFAULT '[]'::jsonb,
  is_published BOOLEAN NOT NULL DEFAULT TRUE,
  created_by UUID REFERENCES neon_auth."user"(id) ON DELETE SET NULL,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);

CREATE INDEX IF NOT EXISTS idx_scenarios_required_skills
  ON public.scenarios USING GIN (required_skills);

CREATE INDEX IF NOT EXISTS idx_scenarios_difficulty_published
  ON public.scenarios (difficulty_level, is_published);

DROP TRIGGER IF EXISTS trg_scenarios_updated_at ON public.scenarios;
CREATE TRIGGER trg_scenarios_updated_at
  BEFORE UPDATE ON public.scenarios
  FOR EACH ROW
  EXECUTE FUNCTION public.set_updated_at();

CREATE TABLE IF NOT EXISTS public.simulation_enrollments (
  id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
  user_id UUID NOT NULL REFERENCES neon_auth."user"(id) ON DELETE CASCADE,
  scenario_id UUID NOT NULL REFERENCES public.scenarios(id) ON DELETE CASCADE,
  status public.enrollment_status NOT NULL DEFAULT 'active',
  started_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  paused_at TIMESTAMPTZ,
  resumed_at TIMESTAMPTZ,
  completed_at TIMESTAMPTZ,
  dropped_at TIMESTAMPTZ,
  elapsed_seconds INTEGER NOT NULL DEFAULT 0,
  pause_count INTEGER NOT NULL DEFAULT 0,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  CONSTRAINT simulation_enrollments_user_scenario_key UNIQUE (user_id, scenario_id),
  CONSTRAINT simulation_enrollments_elapsed_seconds_non_negative CHECK (elapsed_seconds >= 0),
  CONSTRAINT simulation_enrollments_pause_count_non_negative CHECK (pause_count >= 0)
);

CREATE INDEX IF NOT EXISTS idx_simulation_enrollments_user_status
  ON public.simulation_enrollments (user_id, status);

CREATE INDEX IF NOT EXISTS idx_simulation_enrollments_scenario_id
  ON public.simulation_enrollments (scenario_id);

DROP TRIGGER IF EXISTS trg_simulation_enrollments_updated_at ON public.simulation_enrollments;
CREATE TRIGGER trg_simulation_enrollments_updated_at
  BEFORE UPDATE ON public.simulation_enrollments
  FOR EACH ROW
  EXECUTE FUNCTION public.set_updated_at();

CREATE TABLE IF NOT EXISTS public.workspace_code_drafts (
  id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
  user_id UUID NOT NULL REFERENCES neon_auth."user"(id) ON DELETE CASCADE,
  scenario_id UUID NOT NULL REFERENCES public.scenarios(id) ON DELETE CASCADE,
  file_path TEXT NOT NULL,
  code_content TEXT NOT NULL,
  language TEXT NOT NULL DEFAULT 'csharp',
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  CONSTRAINT workspace_code_drafts_user_scenario_file_key UNIQUE (user_id, scenario_id, file_path)
);

CREATE INDEX IF NOT EXISTS idx_workspace_code_drafts_scenario_id
  ON public.workspace_code_drafts (scenario_id);

DROP TRIGGER IF EXISTS trg_workspace_code_drafts_updated_at ON public.workspace_code_drafts;
CREATE TRIGGER trg_workspace_code_drafts_updated_at
  BEFORE UPDATE ON public.workspace_code_drafts
  FOR EACH ROW
  EXECUTE FUNCTION public.set_updated_at();

CREATE TABLE IF NOT EXISTS public.team_feed_messages (
  id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
  user_id UUID NOT NULL REFERENCES neon_auth."user"(id) ON DELETE CASCADE,
  scenario_id UUID NOT NULL REFERENCES public.scenarios(id) ON DELETE CASCADE,
  enrollment_id UUID NOT NULL REFERENCES public.simulation_enrollments(id) ON DELETE CASCADE,
  message_kind TEXT NOT NULL,
  persona_role TEXT NOT NULL,
  author_name TEXT NOT NULL,
  author_title TEXT NOT NULL,
  trigger_type TEXT,
  dedupe_key TEXT,
  status_badge TEXT,
  body TEXT NOT NULL,
  blockers TEXT,
  metadata_json JSONB NOT NULL DEFAULT '{}'::jsonb,
  is_read BOOLEAN NOT NULL DEFAULT FALSE,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  CONSTRAINT team_feed_messages_kind_check CHECK (
    message_kind IN ('team_update', 'status_report')
  ),
  CONSTRAINT team_feed_messages_persona_check CHECK (
    persona_role IN ('project_manager', 'tech_lead', 'qa_tester', 'learner')
  ),
  CONSTRAINT team_feed_messages_status_badge_check CHECK (
    status_badge IS NULL OR status_badge IN ('on_track', 'blocked', 'ready_for_review')
  )
);

CREATE UNIQUE INDEX IF NOT EXISTS team_feed_messages_enrollment_dedupe_key
  ON public.team_feed_messages (enrollment_id, dedupe_key)
  WHERE dedupe_key IS NOT NULL;

CREATE INDEX IF NOT EXISTS idx_team_feed_messages_enrollment_created
  ON public.team_feed_messages (enrollment_id, created_at);

CREATE INDEX IF NOT EXISTS idx_team_feed_messages_user_unread
  ON public.team_feed_messages (user_id, is_read)
  WHERE is_read = FALSE;

DROP TRIGGER IF EXISTS trg_team_feed_messages_updated_at ON public.team_feed_messages;
CREATE TRIGGER trg_team_feed_messages_updated_at
  BEFORE UPDATE ON public.team_feed_messages
  FOR EACH ROW
  EXECUTE FUNCTION public.set_updated_at();

CREATE TABLE IF NOT EXISTS public.task_submissions (
  id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
  user_id UUID NOT NULL REFERENCES neon_auth."user"(id) ON DELETE CASCADE,
  scenario_id UUID NOT NULL REFERENCES public.scenarios(id) ON DELETE CASCADE,
  enrollment_id UUID REFERENCES public.simulation_enrollments(id) ON DELETE SET NULL,
  attempt_number INTEGER NOT NULL,
  parent_submission_id UUID REFERENCES public.task_submissions(id) ON DELETE SET NULL,
  revision_note TEXT,
  status TEXT NOT NULL,
  score INTEGER NOT NULL,
  rating TEXT NOT NULL,
  compiled BOOLEAN NOT NULL DEFAULT FALSE,
  timed_out BOOLEAN NOT NULL DEFAULT FALSE,
  memory_exceeded BOOLEAN NOT NULL DEFAULT FALSE,
  passed_tests INTEGER NOT NULL DEFAULT 0,
  total_tests INTEGER NOT NULL DEFAULT 0,
  compile_ms BIGINT NOT NULL DEFAULT 0,
  execution_ms BIGINT NOT NULL DEFAULT 0,
  code_snapshot_json JSONB NOT NULL DEFAULT '[]'::jsonb,
  feedback_json JSONB NOT NULL DEFAULT '{}'::jsonb,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  CONSTRAINT task_submissions_user_scenario_attempt_key UNIQUE (user_id, scenario_id, attempt_number),
  CONSTRAINT task_submissions_attempt_positive CHECK (attempt_number >= 1),
  CONSTRAINT task_submissions_score_range CHECK (score >= 0 AND score <= 100),
  CONSTRAINT task_submissions_status_check CHECK (
    status IN ('passed', 'needs_revision', 'compile_error', 'runtime_error')
  ),
  CONSTRAINT task_submissions_tests_non_negative CHECK (
    passed_tests >= 0 AND total_tests >= 0 AND passed_tests <= total_tests
  )
);

CREATE INDEX IF NOT EXISTS idx_task_submissions_user_scenario_created
  ON public.task_submissions (user_id, scenario_id, created_at);

CREATE INDEX IF NOT EXISTS idx_task_submissions_scenario_id
  ON public.task_submissions (scenario_id);

DROP TRIGGER IF EXISTS trg_task_submissions_updated_at ON public.task_submissions;
CREATE TRIGGER trg_task_submissions_updated_at
  BEFORE UPDATE ON public.task_submissions
  FOR EACH ROW
  EXECUTE FUNCTION public.set_updated_at();

CREATE TABLE IF NOT EXISTS public.simulated_pull_requests (
  id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
  user_id UUID NOT NULL REFERENCES neon_auth."user"(id) ON DELETE CASCADE,
  scenario_id UUID NOT NULL REFERENCES public.scenarios(id) ON DELETE CASCADE,
  enrollment_id UUID REFERENCES public.simulation_enrollments(id) ON DELETE SET NULL,
  head_submission_id UUID NOT NULL REFERENCES public.task_submissions(id) ON DELETE CASCADE,
  pr_number INTEGER NOT NULL DEFAULT 1,
  source_branch TEXT NOT NULL,
  target_branch TEXT NOT NULL DEFAULT 'main',
  title TEXT NOT NULL,
  description TEXT,
  status TEXT NOT NULL,
  push_count INTEGER NOT NULL DEFAULT 1,
  merged_at TIMESTAMPTZ,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  CONSTRAINT simulated_pull_requests_user_scenario_key UNIQUE (user_id, scenario_id),
  CONSTRAINT simulated_pull_requests_status_check CHECK (
    status IN ('changes_requested', 'approved', 'merged')
  ),
  CONSTRAINT simulated_pull_requests_push_count_positive CHECK (push_count >= 1)
);

CREATE INDEX IF NOT EXISTS idx_simulated_pull_requests_scenario_id
  ON public.simulated_pull_requests (scenario_id);

DROP TRIGGER IF EXISTS trg_simulated_pull_requests_updated_at ON public.simulated_pull_requests;
CREATE TRIGGER trg_simulated_pull_requests_updated_at
  BEFORE UPDATE ON public.simulated_pull_requests
  FOR EACH ROW
  EXECUTE FUNCTION public.set_updated_at();

CREATE TABLE IF NOT EXISTS public.pull_request_comments (
  id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
  pull_request_id UUID NOT NULL REFERENCES public.simulated_pull_requests(id) ON DELETE CASCADE,
  submission_id UUID REFERENCES public.task_submissions(id) ON DELETE SET NULL,
  parent_comment_id UUID REFERENCES public.pull_request_comments(id) ON DELETE CASCADE,
  author_role TEXT NOT NULL,
  author_name TEXT NOT NULL,
  author_title TEXT NOT NULL,
  comment_kind TEXT NOT NULL,
  verdict TEXT,
  severity TEXT,
  file_path TEXT,
  line_number INTEGER,
  code_snippet TEXT,
  body TEXT NOT NULL,
  is_resolved BOOLEAN NOT NULL DEFAULT FALSE,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  CONSTRAINT pull_request_comments_kind_check CHECK (
    comment_kind IN ('review_summary', 'inline', 'reply')
  ),
  CONSTRAINT pull_request_comments_author_role_check CHECK (
    author_role IN ('tech_lead', 'qa_tester', 'project_manager', 'learner')
  ),
  CONSTRAINT pull_request_comments_verdict_check CHECK (
    verdict IS NULL OR verdict IN ('approved', 'changes_requested', 'commented')
  ),
  CONSTRAINT pull_request_comments_severity_check CHECK (
    severity IS NULL OR severity IN ('blocking', 'suggestion', 'praise')
  )
);

CREATE INDEX IF NOT EXISTS idx_pull_request_comments_pr_created
  ON public.pull_request_comments (pull_request_id, created_at);

CREATE TABLE IF NOT EXISTS public.simulation_tasks (
  id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
  enrollment_id UUID NOT NULL REFERENCES public.simulation_enrollments(id) ON DELETE CASCADE,
  user_id UUID NOT NULL REFERENCES neon_auth."user"(id) ON DELETE CASCADE,
  scenario_id UUID NOT NULL REFERENCES public.scenarios(id) ON DELETE CASCADE,
  requirement_id TEXT NOT NULL,
  task_key TEXT NOT NULL,
  title TEXT NOT NULL,
  description TEXT NOT NULL,
  acceptance_criteria JSONB NOT NULL DEFAULT '[]'::jsonb,
  status TEXT NOT NULL DEFAULT 'todo',
  sub_status TEXT,
  owner_kind TEXT NOT NULL DEFAULT 'learner',
  is_learner_eligible BOOLEAN NOT NULL DEFAULT TRUE,
  assignee_persona_id TEXT,
  assignee_name TEXT,
  assignee_title TEXT,
  assignee_initials TEXT,
  script_stage TEXT,
  sort_order INTEGER NOT NULL DEFAULT 0,
  due_at TIMESTAMPTZ NOT NULL,
  assigned_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  status_changed_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  completed_at TIMESTAMPTZ,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  updated_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  CONSTRAINT simulation_tasks_enrollment_requirement_key UNIQUE (enrollment_id, requirement_id),
  CONSTRAINT simulation_tasks_status_check CHECK (
    status IN ('todo', 'in_progress', 'in_review', 'done')
  ),
  CONSTRAINT simulation_tasks_sub_status_check CHECK (
    sub_status IS NULL OR sub_status IN ('changes_requested', 'blocked')
  ),
  CONSTRAINT simulation_tasks_owner_kind_check CHECK (
    owner_kind IN ('unassigned', 'learner', 'teammate')
  )
);

CREATE INDEX IF NOT EXISTS idx_simulation_tasks_user_scenario_sort
  ON public.simulation_tasks (user_id, scenario_id, sort_order);

CREATE INDEX IF NOT EXISTS idx_simulation_tasks_enrollment_status
  ON public.simulation_tasks (enrollment_id, status);

DROP TRIGGER IF EXISTS trg_simulation_tasks_updated_at ON public.simulation_tasks;
CREATE TRIGGER trg_simulation_tasks_updated_at
  BEFORE UPDATE ON public.simulation_tasks
  FOR EACH ROW
  EXECUTE FUNCTION public.set_updated_at();

CREATE TABLE IF NOT EXISTS public.task_status_history (
  id UUID PRIMARY KEY DEFAULT gen_random_uuid(),
  task_id UUID NOT NULL REFERENCES public.simulation_tasks(id) ON DELETE CASCADE,
  user_id UUID NOT NULL REFERENCES neon_auth."user"(id) ON DELETE CASCADE,
  from_status TEXT,
  to_status TEXT NOT NULL,
  sub_status TEXT,
  change_source TEXT NOT NULL DEFAULT 'manual',
  actor_name TEXT,
  actor_role TEXT,
  changed_at TIMESTAMPTZ NOT NULL DEFAULT NOW(),
  note TEXT,
  CONSTRAINT task_status_history_from_status_check CHECK (
    from_status IS NULL OR from_status IN ('todo', 'in_progress', 'in_review', 'done')
  ),
  CONSTRAINT task_status_history_to_status_check CHECK (
    to_status IN ('todo', 'in_progress', 'in_review', 'done')
  ),
  CONSTRAINT task_status_history_sub_status_check CHECK (
    sub_status IS NULL OR sub_status IN ('changes_requested', 'blocked')
  ),
  CONSTRAINT task_status_history_change_source_check CHECK (
    change_source IN ('manual', 'claim', 'auto_draft', 'auto_submission', 'auto_pr', 'auto_chat', 'team_script')
  )
);

CREATE INDEX IF NOT EXISTS idx_task_status_history_task_changed
  ON public.task_status_history (task_id, changed_at);

CREATE TABLE IF NOT EXISTS public.data_protection_keys (
  id SERIAL PRIMARY KEY,
  friendly_name TEXT NOT NULL,
  xml TEXT NOT NULL,
  created_at TIMESTAMPTZ NOT NULL DEFAULT NOW()
);
