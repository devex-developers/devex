# DevEx: A Software Development Work Simulation Platform

You have been appointed as a Junior Developer at a Startup Company! DevEx is a gamified software development work simulation platform designed to bridge the gap between the academe and tech industry by allowing aspiring software developers to experience simulated workplace scenarios related to their field in a risk-free environment.

Built with **ASP.NET Core MVC (.NET 11)**, **Neon PostgreSQL**, and **Neon Auth**.

## Authors
1. Arquillano, Izeah D.
2. Esquejo, Roxane K-Anne D.
3. Narte, Ma. Victoria C.
4. Remolacio, Alexandra Geane M.

## Key Features
* **Simulated Workplace Scenarios:** Catalog of scenarios with company contexts, project requirements, task assignments, and descriptions.
* **In-Browser Coding:** Much like Leetcode. For now, it integrates C#/.NET as it is part of our course learnings.
* **Simulated Team Collaboration:** Scripted events from Project Manager, Senior Developer, and QA Tester personas, status report posting, and simulated pull request code reviews.
* **Task Evaluation & Feedback:** Automated grading against test results, correctness, code quality checks, scoring, and revision/resubmission history.
* **Learning Progress:** Dashboards summarizing completed/in-progress simulations, skill performance metrics, and completion summaries.

## Branch Structure
| Branch Type | Naming Convention | Example | Description |
| :--- | :--- | :--- | :--- |
| **Main** | `main` | `main` | Production-ready stable release. |
| **Development** | `dev` | `dev` | Integration branch for ongoing sprint development. |
| **Feature** | `feat/DEVEX-##-feature-name` | `feat/DEVEX-74-add-auth` | New features or user stories. |
| **Bugfix** | `bugfix/DEVEX-##-issue-name` | `bugfix/DEVEX-82-fix-footer` | Bug and defect fixes. |
| **Hotfix** | `hotfix/DEVEX-##-critical-fix` | `hotfix/DEVEX-91-fix-login` | Critical production or blocking fixes. |

## Getting Started

### Prerequisites
- [.NET 11 SDK](https://dotnet.microsoft.com/download)
- A [Neon](https://neon.tech) PostgreSQL database with **Neon Auth** enabled

### Environment Variables

Copy `.env.example` to `.env.local` in the repository root and configure the following variables before running the app:

| Variable | Required | Description |
| --- | --- | --- |
| `DATABASE_URL` | Yes | Direct Neon PostgreSQL connection string (used for migrations/SQL scripts). |
| `DATABASE_URL_POOLED` | Recommended | Pooled Neon PostgreSQL connection string used by the application at runtime. |
| `NEON_AUTH_BASE_URL` | Yes | Base URL from **Neon Console → Auth** (e.g., `https://<endpoint>.neonauth.<region>.aws.neon.tech/neondb/auth`). |
| `NEON_AUTH_COOKIE_SECRET` | Yes | Random secret (minimum 32 characters). Generate with `openssl rand -base64 32`. |
| `APP_URL` | No | Public application URL used for password reset & auth callback redirects (defaults to current request origin). |

Make sure **Neon Auth** is enabled on your Neon branch and your local URL (`http://localhost:5165` / `https://localhost:7243`) is added to **Trusted Origins**, then apply the database schema:

```bash
source .env.local && psql "$DATABASE_URL" -f db/schema.sql
```

### Run the Development Server

```bash
dotnet restore devex/devex.csproj
dotnet watch run --project devex/devex.csproj
```

Or without watch mode:

```bash
dotnet run --project devex/devex.csproj
```

### API Endpoints

| Method | Endpoint | Description |
| --- | --- | --- |
| `GET` | `/api/health` | Health check endpoint |
| `POST` | `/api/auth/register` | Register a new `learner` account + initialize developer profile (FR-01, FR-03, FR-38) |
| `POST` | `/api/auth/login` | Sign in with email & password via Neon Auth; blocks deactivated accounts (FR-02, FR-37) |
| `POST` | `/api/auth/logout` | Revoke active Neon Auth session (FR-02) |
| `GET` | `/api/auth/session` | Validate session cookie and return user, session, and profile |
| `POST` | `/api/auth/password-reset/request` | Initiate password reset email |
| `POST` | `/api/auth/password-reset/confirm` | Confirm password reset with one-time token |
| `ANY` | `/api/auth/{**path}` | Catch-all proxy to Neon Auth |
| `GET` | `/api/profile` | Get authenticated user's developer profile (FR-03) |
| `PATCH` | `/api/profile` | Update authenticated user's developer profile (FR-03) |
| `DELETE` | `/api/profile` | Permanently delete authenticated user's account and personal data (FR-04) |
| `GET` | `/api/scenarios` | Browse, search, and filter published scenarios with user enrollment state (FR-05, FR-07, FR-08) |
| `GET` | `/api/scenarios/{idOrCode}` | Get full details and enrollment state for a published scenario (FR-06, FR-07) |
| `GET` | `/api/enrollments` | List authenticated user's enrollments with optional `status` filter (`active`, `paused`, `completed`, `dropped`) (FR-07) |
| `GET` | `/api/enrollments/{idOrCode}` | Get a single enrollment by enrollment ID, scenario ID, or scenario code (FR-07) |
| `POST` | `/api/enrollments` | Enroll (or re-enroll after dropping) a learner in a scenario in the `active` state (FR-07) |
| `POST` | `/api/enrollments/{idOrCode}/pause` | Pause an `active` simulation enrollment and record elapsed time (FR-07) |
| `POST` | `/api/enrollments/{idOrCode}/resume` | Resume a `paused` simulation enrollment back to `active` (FR-07) |
| `POST` | `/api/enrollments/{idOrCode}/drop` | Drop an `active` or `paused` simulation enrollment (allows re-enrolling later) |
| `GET` | `/api/team-feed` | Load Dashboard overview metrics, enrolled squad channels, and selected channel feed (DEVEX-84, DEVEX-114, FR-22, FR-23) |
| `GET` | `/api/team-feed/unread-count` | Get total unread scripted team updates across enrolled squads (DEVEX-84, DEVEX-113, DEVEX-114) |
| `GET` | `/api/team-feed/{code}` | Read channel metadata and filtered team updates/status reports for a scenario (DEVEX-84, DEVEX-113, DEVEX-114, FR-22, FR-23) |
| `POST` | `/api/team-feed/{code}/status-reports` | Post a structured learner standup/status report and trigger a contextual teammate reply (DEVEX-84, DEVEX-113, FR-23) |
| `POST` | `/api/team-feed/{code}/read` | Mark unread team updates in a squad channel as read (DEVEX-84, DEVEX-114, FR-22) |
| `GET` | `/api/workspace/{idOrCode}/submissions` | List authenticated learner's historical submissions and score summary for a scenario (DEVEX-87, FR-29) |
| `GET` | `/api/workspace/{idOrCode}/submissions/{submissionId}` | Inspect a historical submission's code snapshot, evaluation score, and feedback log (DEVEX-87, FR-29) |
| `POST` | `/api/workspace/{idOrCode}/submissions` | Evaluate and persist a new task submission or revision attempt (DEVEX-87, FR-28, FR-29) |
| `POST` | `/api/workspace/{idOrCode}/submissions/{submissionId}/restore` | Restore a historical submission's code snapshot into the active workspace draft for revision (DEVEX-87, FR-28) |

## Deploy on Vercel (Container Runtime)

This repository is pre-configured with a multi-stage `Dockerfile` and `vercel.json` (`"framework": "container"`) so Vercel builds and runs the ASP.NET Core MVC app on its Container Runtime (Fluid Compute):

1. Push this repository to GitHub.
2. In the [Vercel Dashboard](https://vercel.com/new), click **Add New → Project** and import your `devex` repository.
3. Verify **Framework Preset** is detected as **Container** (via `vercel.json`) and **Root Directory** is `.` (repo root).
4. Add the required Environment Variables (`DATABASE_URL`, `DATABASE_URL_POOLED`, `NEON_AUTH_BASE_URL`, `NEON_AUTH_COOKIE_SECRET`, `APP_URL`).
5. Click **Deploy**.
6. Once deployed, copy your production URL (e.g., `https://your-app.vercel.app`), set `APP_URL` to it in Vercel, and add it to **Neon Console → Auth → Trusted Origins**.

## Development Workflow

All work is tracked via **Jira DEVEX** work item keys so designs, branches, commits, and pull requests stay automatically linked across tools.

### 1. Pick and Claim a Work Item in Jira
1. Open the active sprint board, assign an item to yourself, and move your assigned work item (e.g `DEVEX-##`) from **To Do** to **In Progress**.
2. Copy the exact Jira work item key (e.g., `DEVEX-74`).

### 2. Design Handoff in Figma (UI / `needs-design` labels)
1. Name Figma pages, sections, or frames using the Jira work item key prefix:
   *Example:* `[DEVEX-74] Registration, Login & Profile UI`
2. Paste the Figma frame or URL into the Jira work item's **Design** section.

### 3. Branching and Git Workflow
All feature and fix branches must branch off **`dev`** and target **`dev`** via Pull Request. Direct pushes to `main` and `dev` are restricted.

```bash
git checkout dev
git pull origin dev
git checkout -b feat/DEVEX-74-add-auth
```

### 4. Committing & Pushing Changes
Include the exact Jira work item key (`DEVEX-##`) in every commit message:

```bash
git add .
git commit -m "feat(auth): DEVEX-74 configure session validation"
git push -u origin feat/DEVEX-74-add-auth
```

### 5. Pull Request & Review (`-> dev`)
1. Open a Pull Request on GitHub merging your branch into **`dev`**.
2. Format the **PR Title** with the Jira key: `feat(auth): DEVEX-74 add secure authentication and session tokens`
3. Reference the Jira work item key, attach Figma links if applicable, and summarize local testing.
