-- Built-in Scenarios Seed Data

INSERT INTO public.scenarios (
  code,
  title,
  role_track,
  difficulty_level,
  source_type,
  xp_reward,
  estimated_minutes,
  required_skills,
  company_context,
  team_context,
  project_brief,
  starter_files,
  is_published
) VALUES
(
  'SCEN-CS-001',
  'Daily Payroll & Overtime Engine',
  'Backend C# Developer',
  'beginner'::public.difficulty_level,
  'built_in'::public.scenario_source,
  100,
  45,
  ARRAY['C# Fundamentals', 'Control Flow', 'Decimal Precision', 'Unit Testing']::TEXT[],
  '{
    "name": "DevEx BPO",
    "location": "Ortigas Center, Pasig",
    "industry": "Business Process Outsourcing",
    "summary": "Ortigas BPO is migrating from legacy Excel timesheets to a centralized .NET HR portal to eliminate manual payroll computation errors."
  }'::JSONB,
  '{
    "squadName": "Core HR Systems Squad",
    "leadRole": "Senior .NET Engineer",
    "ticketId": "TALA-104",
    "sprintGoal": "Deliver an accurate, unit-tested daily payroll and overtime calculation engine."
  }'::JSONB,
  '{
    "overview": "Implement the daily payroll calculation logic for regular shifts, overtime, regular holidays, and night differential.",
    "functionalRequirements": [
      {
        "id": "FR-01",
        "title": "Regular & Overtime Pay",
        "description": "Compute standard 8-hour shift at 100% base rate and regular overtime (>8 hrs) at 125%.",
        "acceptanceCriteria": [
          "Shifts up to 8 hours are paid at 100% of HourlyRate.",
          "Hours beyond 8 are paid at 125% of HourlyRate on non-holidays."
        ]
      },
      {
        "id": "FR-02",
        "title": "Regular Holiday & Night Differential",
        "description": "Apply 200% base rate and 260% overtime rate on regular holidays, plus a flat 10% night differential (10:00 PM–6:00 AM) up to 8 hours.",
        "acceptanceCriteria": [
          "Regular holiday base hours use 200% rate; overtime hours use 260% rate.",
          "Night differential adds 10% of base hourly pay for up to 8 night hours."
        ]
      },
      {
        "id": "FR-03",
        "title": "Validation & Rounding",
        "description": "Guard against invalid inputs and round final monetary amounts.",
        "acceptanceCriteria": [
          "Throw ArgumentOutOfRangeException for negative rates or >24-hour shifts.",
          "Round final monetary amounts to 2 decimal places using MidpointRounding.AwayFromZero."
        ]
      }
    ],
    "constraints": [
      "Use decimal for all monetary calculations.",
      "Do not alter public method signatures in PayrollCalculator."
    ]
  }'::JSONB,
  '[
    {
      "virtualPath": "Services/PayrollCalculator.cs",
      "diskSourcePath": "db/seed/starters/SCEN-CS-001/Services/PayrollCalculator.cs",
      "isReadOnly": false,
      "isEntryPoint": true,
      "sortOrder": 1
    },
    {
      "virtualPath": "Models/ShiftRecord.cs",
      "diskSourcePath": "db/seed/starters/SCEN-CS-001/Models/ShiftRecord.cs",
      "isReadOnly": true,
      "isEntryPoint": false,
      "sortOrder": 2
    }
  ]'::JSONB,
  TRUE
),
(
  'SCEN-CS-002',
  'Legacy Order Parser & Inventory Reconciler',
  'Backend C# Developer',
  'intermediate'::public.difficulty_level,
  'built_in'::public.scenario_source,
  250,
  60,
  ARRAY['LINQ', 'Collections & Dictionaries', 'String Parsing', 'Exception Handling']::TEXT[],
  '{
    "name": "KahaLogistics",
    "location": "Laguna",
    "industry": "Warehousing & Distribution",
    "summary": "KahaLogistics processes high-volume pipe-delimited barcode scanner logs from regional fulfillment centers."
  }'::JSONB,
  '{
    "squadName": "Warehouse Automation Squad",
    "leadRole": "Staff Backend Engineer",
    "ticketId": "KAHA-218",
    "sprintGoal": "Build a resilient batch log parser and in-memory inventory reconciler."
  }'::JSONB,
  '{
    "overview": "Parse pipe-delimited scanner logs, reconcile SKU stock levels sequentially, and produce summary analytics using LINQ.",
    "functionalRequirements": [
      {
        "id": "FR-01",
        "title": "Resilient Log Parsing",
        "description": "Parse TIMESTAMP|SKU|ACTION|QUANTITY rows for INBOUND, OUTBOUND, and ADJUSTMENT.",
        "acceptanceCriteria": [
          "Malformed rows are collected in ParsingErrors without aborting batch processing."
        ]
      },
      {
        "id": "FR-02",
        "title": "Sequential Stock Reconciliation",
        "description": "Reconcile stock sequentially in-memory and prevent negative inventory.",
        "acceptanceCriteria": [
          "Block OUTBOUND rows that would cause negative inventory and log InsufficientStockAlert."
        ]
      },
      {
        "id": "FR-03",
        "title": "LINQ Analytics",
        "description": "Summarize outbound volume and low-stock SKUs.",
        "acceptanceCriteria": [
          "Return top 3 SKUs by outbound volume.",
          "Return all SKUs ending below 10 units."
        ]
      }
    ],
    "constraints": [
      "Process rows sequentially in-memory.",
      "Use LINQ for final reporting projections."
    ]
  }'::JSONB,
  '[
    {
      "virtualPath": "Services/InventoryReconciler.cs",
      "diskSourcePath": "db/seed/starters/SCEN-CS-002/Services/InventoryReconciler.cs",
      "isReadOnly": false,
      "isEntryPoint": true,
      "sortOrder": 1
    },
    {
      "virtualPath": "Models/ReconciliationModels.cs",
      "diskSourcePath": "db/seed/starters/SCEN-CS-002/Models/ReconciliationModels.cs",
      "isReadOnly": true,
      "isEntryPoint": false,
      "sortOrder": 2
    }
  ]'::JSONB,
  TRUE
),
(
  'SCEN-CS-003',
  'Broken Checkout & Promo-Code Controller',
  'Backend C# Developer',
  'intermediate'::public.difficulty_level,
  'built_in'::public.scenario_source,
  250,
  60,
  ARRAY['ASP.NET Core MVC', 'Dependency Injection', 'Model Binding', 'Debugging']::TEXT[],
  '{
    "name": "SariCart",
    "location": "Metro Manila",
    "industry": "Hyperlocal E-Commerce",
    "summary": "SariCart is a hyperlocal grocery platform whose broken ASP.NET Core MVC checkout branch is blocking an upcoming payday sale."
  }'::JSONB,
  '{
    "squadName": "Storefront & Checkout Squad",
    "leadRole": "Lead Full-Stack Engineer",
    "ticketId": "SARI-309",
    "sprintGoal": "Stabilize checkout DI lifetimes, model binding, and promo-code submission."
  }'::JSONB,
  '{
    "overview": "Diagnose and fix dependency injection lifetime mismatches, nullable model binding issues, and duplicate promo-code submissions.",
    "functionalRequirements": [
      {
        "id": "FR-01",
        "title": "DI Lifetime Resolution",
        "description": "Fix DI lifetime mismatch where a scoped DbContext is injected into a singleton discount cache.",
        "acceptanceCriteria": [
          "No captive dependency or InvalidOperationException at startup/request time."
        ]
      },
      {
        "id": "FR-02",
        "title": "Nullable Model Binding",
        "description": "Fix nullable reference type model binding on optional delivery notes while enforcing delivery address.",
        "acceptanceCriteria": [
          "DeliveryAddress is required; DeliveryNotes is optional."
        ]
      },
      {
        "id": "FR-03",
        "title": "PRG & Promo-Code Idempotency",
        "description": "Prevent promo-code stacking on browser refresh.",
        "acceptanceCriteria": [
          "Implement Post-Redirect-Get (PRG) pattern on checkout submission."
        ]
      }
    ],
    "constraints": [
      "Preserve existing MVC route conventions."
    ]
  }'::JSONB,
  '[
    {
      "virtualPath": "Controllers/CheckoutController.cs",
      "diskSourcePath": "db/seed/starters/SCEN-CS-003/Controllers/CheckoutController.cs",
      "isReadOnly": false,
      "isEntryPoint": true,
      "sortOrder": 1
    },
    {
      "virtualPath": "Models/CheckoutRequest.cs",
      "diskSourcePath": "db/seed/starters/SCEN-CS-003/Models/CheckoutRequest.cs",
      "isReadOnly": false,
      "isEntryPoint": false,
      "sortOrder": 2
    },
    {
      "virtualPath": "Services/DiscountCacheService.cs",
      "diskSourcePath": "db/seed/starters/SCEN-CS-003/Services/DiscountCacheService.cs",
      "isReadOnly": false,
      "isEntryPoint": false,
      "sortOrder": 3
    }
  ]'::JSONB,
  TRUE
),
(
  'SCEN-CS-004',
  'Flash-Sale Ticket Reservation Engine',
  'Backend C# Developer',
  'advanced'::public.difficulty_level,
  'built_in'::public.scenario_source,
  500,
  90,
  ARRAY['Async/Await', 'Entity Framework Core', 'Concurrency Control', 'REST API Design']::TEXT[],
  '{
    "name": "Tiket PH",
    "location": "BGC, Taguig",
    "industry": "Online Event Ticketing",
    "summary": "Tiket PH is experiencing VIP ticket overselling during high-concurrency flash-sale drops."
  }'::JSONB,
  '{
    "squadName": "High-Throughput Core Squad",
    "leadRole": "Principal Systems Architect",
    "ticketId": "TIX-412",
    "sprintGoal": "Eliminate overselling with optimistic concurrency, hold expiration, and idempotency."
  }'::JSONB,
  '{
    "overview": "Implement an async ticket reservation endpoint with optimistic concurrency retries, dynamic hold expiration, and idempotency key support.",
    "functionalRequirements": [
      {
        "id": "FR-01",
        "title": "Async Reservation & Quantity Cap",
        "description": "Expose async reservation endpoint accepting ShowId, TierId, UserId, and Quantity <= 4.",
        "acceptanceCriteria": [
          "Reject requests with Quantity <= 0 or Quantity > 4."
        ]
      },
      {
        "id": "FR-02",
        "title": "Optimistic Concurrency & Hold Expiration",
        "description": "Use EF Core optimistic concurrency token with a bounded 3-attempt retry loop and 10-minute PendingPayment hold expiration.",
        "acceptanceCriteria": [
          "Return HTTP 409 Conflict when all 3 concurrency retry attempts are exhausted.",
          "Exclude expired (>10 min) PendingPayment holds dynamically in availability queries."
        ]
      },
      {
        "id": "FR-03",
        "title": "Idempotency-Key Support",
        "description": "Support Idempotency-Key header to prevent duplicate deductions on network retries.",
        "acceptanceCriteria": [
          "Repeated requests with the same Idempotency-Key return the original reservation result without deducting inventory again."
        ]
      }
    ],
    "constraints": [
      "Use async/await throughout with CancellationToken propagation."
    ]
  }'::JSONB,
  '[
    {
      "virtualPath": "Controllers/ReservationsController.cs",
      "diskSourcePath": "db/seed/starters/SCEN-CS-004/Controllers/ReservationsController.cs",
      "isReadOnly": false,
      "isEntryPoint": true,
      "sortOrder": 1
    },
    {
      "virtualPath": "Models/ReservationModels.cs",
      "diskSourcePath": "db/seed/starters/SCEN-CS-004/Models/ReservationModels.cs",
      "isReadOnly": true,
      "isEntryPoint": false,
      "sortOrder": 2
    }
  ]'::JSONB,
  TRUE
)
ON CONFLICT (code) DO UPDATE SET
  title = EXCLUDED.title,
  role_track = EXCLUDED.role_track,
  difficulty_level = EXCLUDED.difficulty_level,
  source_type = EXCLUDED.source_type,
  xp_reward = EXCLUDED.xp_reward,
  estimated_minutes = EXCLUDED.estimated_minutes,
  required_skills = EXCLUDED.required_skills,
  company_context = EXCLUDED.company_context,
  team_context = EXCLUDED.team_context,
  project_brief = EXCLUDED.project_brief,
  starter_files = EXCLUDED.starter_files,
  is_published = EXCLUDED.is_published;
