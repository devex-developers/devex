using devex.Models;

namespace devex.Services;

/// <summary>
/// Standardized C# / .NET 11 scenario authoring templates to eliminate boilerplate
/// and prevent content creation bottlenecks (Spec: FR-36, R-01, R-02).
/// </summary>
public static class ScenarioAuthoringTemplates
{
    private static readonly ScenarioEvaluationCriteriaDto StandardCriteria = new(
        CorrectnessWeight: 75,
        BuildWeight: 15,
        QualityWeight: 10,
        PassThreshold: 75,
        RequireAllTestsPass: true,
        CustomChecks:
        [
            "Zero compiler warnings in submitted C# files",
            "Guard against null or out-of-range inputs with descriptive exceptions",
            "Preserve all read-only contract types and public method signatures"
        ]);

    private static readonly ScenarioRunnerSpecDto StandardRunner = new(
        TargetFramework: RunnerSpecValidator.SupportedTargetFramework,
        TimeoutSeconds: 5,
        MemoryLimitMb: 256,
        CpuLimit: "0.5",
        NetworkDisabled: true);

    public static IReadOnlyList<ScenarioTemplateDto> GetAll() =>
    [
        BuildServiceEngineTemplate(),
        BuildParserPipelineTemplate(),
        BuildAspNetControllerTemplate(),
        BuildAsyncConcurrencyTemplate()
    ];

    public static ScenarioTemplateDto? FindById(string? id)
    {
        if (string.IsNullOrWhiteSpace(id)) return null;
        return GetAll().FirstOrDefault(t => string.Equals(t.Id, id.Trim(), StringComparison.OrdinalIgnoreCase));
    }

    private static ScenarioTemplateDto BuildServiceEngineTemplate() => new(
        Id: "csharp-service-engine",
        Name: "Business Logic & Calculation Engine",
        Summary: "Beginner template with a read-only domain record, a calculation service containing intentional edge-case defects, sample harness, and 5 unit tests.",
        DifficultyLevel: "beginner",
        RoleTrack: "Backend C# Developer",
        XpReward: 100,
        EstimatedMinutes: 45,
        RequiredSkills: ["C# Fundamentals", "Control Flow", "Decimal Precision", "Unit Testing"],
        CompanyContext: new(
            Name: "Baybayin Fintech",
            Location: "Makati City",
            Industry: "Financial Services",
            Summary: "Baybayin Fintech automates SME invoice billing and late-fee calculations inside its .NET core billing engine."),
        TeamContext: new(
            SquadName: "Billing Core Squad",
            LeadRole: "Senior .NET Engineer",
            TicketId: "BILL-101",
            SprintGoal: "Deliver an accurate, unit-tested invoice total and discount calculator with strict decimal rounding."),
        TeamScripts: new(
            PmName: "Claire Mendoza",
            PmTitle: "Project Manager",
            LeadName: "Marco Reyes",
            QaName: "Bea Navarro",
            QaTitle: "QA Automation Engineer",
            KickoffPm: "Hey, {TicketId} is assigned to you for {CompanyName}. {SprintGoal} Drop a status update here if you get stuck.",
            KickoffLead: "Hi, I'm Marco. Start by checking Models/InvoiceModels.cs, then fix Services/InvoiceCalculator.cs. Watch the 10,000 threshold and MidpointRounding.AwayFromZero.",
            FirstDraftSaved: "Saw your first save on {TicketId}. Double-check that negative subtotals throw ArgumentOutOfRangeException.",
            AllTestsPassedLead: "All tests are passing on {TicketId}. Open a PR whenever you're ready for review.",
            BlockedHints:
            [
                new(["round", "vat", "midpoint", "awayfromzero"], "Use `Math.Round(value, 2, MidpointRounding.AwayFromZero)` for discount and VAT."),
                new(["discount", "10000", "threshold", "10%"], "Apply `0.10m` discount only when `input.Subtotal >= 10_000m`, then compute 12% VAT on the discounted taxable amount."),
                new(["negative", "exception", "validation"], "Throw `ArgumentOutOfRangeException` when `input.Subtotal < 0m` before calculating totals.")
            ]),
        Overview: "Implement the invoice calculation service so subtotal, tiered discounts, VAT, and late fees are computed accurately using decimal arithmetic.",
        FunctionalRequirements:
        [
            new("FR-01", "Subtotal & Tiered Discount", "Apply a 10% discount when subtotal is at least 10,000.00; otherwise 0%.", [
                "Subtotals below 10,000.00 receive no discount.",
                "Subtotals >= 10,000.00 receive a 10% discount rounded away from zero."
            ]),
            new("FR-02", "12% VAT & Input Validation", "Compute 12% VAT on the discounted amount and reject negative values.", [
                "Throw ArgumentOutOfRangeException for negative subtotal.",
                "Round all monetary fields to 2 decimal places using MidpointRounding.AwayFromZero."
            ])
        ],
        Constraints:
        [
            "Use decimal for all monetary calculations.",
            "Do not alter public method signatures in InvoiceCalculator or InvoiceInput."
        ],
        Tasks:
        [
            new("TASK-1", "Review billing specification & contract", "Inspect InvoiceInput and InvoiceSummary records before modifying logic.", [
                "Understand threshold rules and rounding mode."
            ], 2, 1),
            new("TASK-2", "Fix discount threshold and VAT rounding", "Update InvoiceCalculator.Calculate to pass all FR-01 and FR-02 tests.", [
                "All 5 predefined unit tests pass without compiler warnings."
            ], 4, 2)
        ],
        StarterFiles:
        [
            new(
                VirtualPath: "Services/InvoiceCalculator.cs",
                Content: """
                    using DevEx.Scenario.Billing.Models;

                    namespace DevEx.Scenario.Billing.Services;

                    public sealed class InvoiceCalculator
                    {
                        public InvoiceSummary Calculate(InvoiceInput input)
                        {
                            // TODO (BUG): Validate negative subtotal and apply 10% discount when Subtotal >= 10_000m.
                            var discount = 0m;
                            var taxable = input.Subtotal - discount;
                            var vat = Math.Round(taxable * 0.12m, 2); // BUG: uses ToEven instead of AwayFromZero
                            var total = taxable + vat;

                            return new InvoiceSummary(input.InvoiceNo, input.Subtotal, discount, vat, total);
                        }
                    }
                    """,
                IsReadOnly: false,
                IsEntryPoint: true,
                SortOrder: 1),
            new(
                VirtualPath: "Models/InvoiceModels.cs",
                Content: """
                    namespace DevEx.Scenario.Billing.Models;

                    public sealed record InvoiceInput(string InvoiceNo, decimal Subtotal);

                    public sealed record InvoiceSummary(
                        string InvoiceNo,
                        decimal Subtotal,
                        decimal Discount,
                        decimal Vat,
                        decimal Total);
                    """,
                IsReadOnly: true,
                IsEntryPoint: false,
                SortOrder: 2)
        ],
        TestSuiteSource: """
            using DevEx.Scenario.Billing.Models;
            using DevEx.Scenario.Billing.Services;

            namespace DevEx.TestHarness;

            public static class ScenarioTests
            {
                public static IReadOnlyList<DevExTestCase> GetTests() =>
                [
                    new("T1", "Subtotal below threshold applies zero discount and 12% VAT", "FR-01", () =>
                    {
                        var calc = new InvoiceCalculator();
                        var res = calc.Calculate(new InvoiceInput("INV-01", 1000m));
                        DevExAssert.Equal(0.00m, res.Discount, "Discount");
                        DevExAssert.Equal(120.00m, res.Vat, "Vat");
                        DevExAssert.Equal(1120.00m, res.Total, "Total");
                    }),
                    new("T2", "Subtotal at 10,000 threshold applies 10% discount", "FR-01", () =>
                    {
                        var calc = new InvoiceCalculator();
                        var res = calc.Calculate(new InvoiceInput("INV-02", 10_000m));
                        DevExAssert.Equal(1000.00m, res.Discount, "Discount");
                        DevExAssert.Equal(1080.00m, res.Vat, "Vat");
                        DevExAssert.Equal(10080.00m, res.Total, "Total");
                    }),
                    new("T3", "Zero subtotal produces zero totals", "FR-01", () =>
                    {
                        var calc = new InvoiceCalculator();
                        var res = calc.Calculate(new InvoiceInput("INV-03", 0m));
                        DevExAssert.Equal(0.00m, res.Total, "Total");
                    }),
                    new("T4", "Midpoint VAT rounds away from zero", "FR-02", () =>
                    {
                        var calc = new InvoiceCalculator();
                        var res = calc.Calculate(new InvoiceInput("INV-04", 100.0416667m));
                        DevExAssert.Equal(12.01m, res.Vat, "Vat MidpointRounding.AwayFromZero");
                    }),
                    new("T5", "Negative subtotal throws ArgumentOutOfRangeException", "FR-02", () =>
                    {
                        var calc = new InvoiceCalculator();
                        DevExAssert.Throws<ArgumentOutOfRangeException>(() =>
                            calc.Calculate(new InvoiceInput("INV-05", -50m)));
                    })
                ];
            }
            """,
        SampleRunnerSource: """
            using DevEx.Scenario.Billing.Models;
            using DevEx.Scenario.Billing.Services;

            namespace DevEx.TestHarness;

            public static class ScenarioEntry
            {
                public static void Run()
                {
                    var calc = new InvoiceCalculator();
                    foreach (var sample in new[] { new InvoiceInput("INV-101", 2500m), new InvoiceInput("INV-102", 12000m) })
                    {
                        var res = calc.Calculate(sample);
                        Console.WriteLine($"{res.InvoiceNo}: Subtotal={res.Subtotal:F2}, Discount={res.Discount:F2}, VAT={res.Vat:F2}, Total={res.Total:F2}");
                    }
                }
            }
            """,
        EvaluationCriteria: StandardCriteria,
        RunnerSpec: StandardRunner);

    private static ScenarioTemplateDto BuildParserPipelineTemplate() => new(
        Id: "csharp-parser-pipeline",
        Name: "Data Parser & LINQ Aggregation Pipeline",
        Summary: "Intermediate template for parsing delimited logs/CSV rows, handling malformed lines safely, and aggregating metrics with LINQ.",
        DifficultyLevel: "intermediate",
        RoleTrack: "Backend C# Developer",
        XpReward: 250,
        EstimatedMinutes: 60,
        RequiredSkills: ["LINQ", "String Parsing", "Collections & Dictionaries", "Exception Handling"],
        CompanyContext: new(
            Name: "LakasGrid Energy",
            Location: "Cebu IT Park",
            Industry: "Energy Telemetry",
            Summary: "LakasGrid ingests smart-meter CSV batches from regional substations and summarizes peak kWh usage."),
        TeamContext: new(
            SquadName: "Telemetry Ingestion Squad",
            LeadRole: "Staff Backend Engineer",
            TicketId: "GRID-204",
            SprintGoal: "Parse telemetry batches safely without crashing on corrupt rows and compute per-region totals."),
        TeamScripts: new(
            PmName: "Paolo Villanueva",
            PmTitle: "Technical Project Manager",
            LeadName: "Danica Tan",
            QaName: "Jules Castro",
            QaTitle: "QA Systems Analyst",
            KickoffPm: "Hey, {TicketId} is yours for {CompanyName}. {SprintGoal} Keep us posted here as you test.",
            KickoffLead: "Hi, I'm Danica. Inspect Models/TelemetryModels.cs and harden Services/TelemetryAggregator.cs so corrupt rows increment MalformedRowCount instead of throwing.",
            FirstDraftSaved: "Saw your first save on {TicketId}. Remember to normalize region keys to uppercase before aggregating.",
            AllTestsPassedLead: "All telemetry tests are green on {TicketId}. Ready for PR review whenever you are.",
            BlockedHints:
            [
                new(["header", "blank", "empty", "skip"], "Trim each line and `continue` if blank or starting with `REGION,` (case-insensitive) without incrementing `MalformedRowCount`."),
                new(["parse", "malformed", "negative", "tryparse"], "Check `parts.Length == 3`, use `decimal.TryParse(..., CultureInfo.InvariantCulture, out var kwh)`, and treat `kwh < 0` as malformed."),
                new(["top", "region", "linq", "case"], "Normalize keys with `.Trim().ToUpperInvariant()` and select `TopRegion` via `.OrderByDescending(kv => kv.Value).Select(kv => kv.Key).FirstOrDefault()`.")
            ]),
        Overview: "Implement a resilient CSV batch parser that skips malformed rows, records parse error counts, and aggregates valid kilowatt-hour totals by region using LINQ.",
        FunctionalRequirements:
        [
            new("FR-01", "Safe Line Parsing", "Parse REGION,METER_ID,KWH lines while trimming whitespace and skipping malformed entries.", [
                "Ignore blank lines and header rows starting with REGION.",
                "Increment MalformedRowCount for invalid column count or negative/non-numeric KWH."
            ]),
            new("FR-02", "Regional LINQ Aggregation", "Aggregate total kWh per region (case-insensitive) and identify the highest-usage region.", [
                "Region keys are normalized to uppercase.",
                "Return TopRegion = null when there are no valid readings."
            ])
        ],
        Constraints:
        [
            "Never throw unhandled FormatException on corrupt input rows.",
            "Do not alter public signatures on TelemetryAggregator or BatchReport."
        ],
        Tasks:
        [
            new("TASK-1", "Harden CSV parsing", "Handle blank lines, headers, malformed numbers, and negative readings cleanly.", [
                "Malformed rows increment MalformedRowCount without throwing."
            ], 3, 1),
            new("TASK-2", "Implement regional totals & top region", "Group valid rows case-insensitively and compute TopRegion.", [
                "All FR-01 and FR-02 unit tests pass."
            ], 6, 2)
        ],
        StarterFiles:
        [
            new(
                VirtualPath: "Services/TelemetryAggregator.cs",
                Content: """
                    using System.Globalization;
                    using DevEx.Scenario.Telemetry.Models;

                    namespace DevEx.Scenario.Telemetry.Services;

                    public sealed class TelemetryAggregator
                    {
                        public BatchReport Process(IEnumerable<string> rawLines)
                        {
                            // TODO (BUG): Guard null input, skip headers/blank lines, handle malformed rows safely,
                            // and aggregate case-insensitively by uppercase region key.
                            var totals = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);
                            var valid = 0;
                            var malformed = 0;

                            foreach (var line in rawLines)
                            {
                                var parts = line.Split(',');
                                var region = parts[0];
                                var kwh = decimal.Parse(parts[2], CultureInfo.InvariantCulture);
                                totals[region] = totals.GetValueOrDefault(region) + kwh;
                                valid++;
                            }

                            return new BatchReport(valid, malformed, totals, totals.Keys.FirstOrDefault());
                        }
                    }
                    """,
                IsReadOnly: false,
                IsEntryPoint: true,
                SortOrder: 1),
            new(
                VirtualPath: "Models/TelemetryModels.cs",
                Content: """
                    namespace DevEx.Scenario.Telemetry.Models;

                    public sealed record BatchReport(
                        int ValidRowCount,
                        int MalformedRowCount,
                        IReadOnlyDictionary<string, decimal> TotalsByRegion,
                        string? TopRegion);
                    """,
                IsReadOnly: true,
                IsEntryPoint: false,
                SortOrder: 2)
        ],
        TestSuiteSource: """
            using DevEx.Scenario.Telemetry.Services;

            namespace DevEx.TestHarness;

            public static class ScenarioTests
            {
                public static IReadOnlyList<DevExTestCase> GetTests() =>
                [
                    new("T1", "Valid rows aggregate kWh per uppercase region", "FR-02", () =>
                    {
                        var agg = new TelemetryAggregator();
                        var report = agg.Process(["cebu,M-1,12.5", "CEBU,M-2,7.5", "davao,M-3,30.0"]);
                        DevExAssert.Equal(3, report.ValidRowCount, "ValidRowCount");
                        DevExAssert.Equal(0, report.MalformedRowCount, "MalformedRowCount");
                        DevExAssert.Equal(20.0m, report.TotalsByRegion["CEBU"], "CEBU total");
                        DevExAssert.Equal("DAVAO", report.TopRegion, "TopRegion");
                    }),
                    new("T2", "Header and blank lines are ignored without error", "FR-01", () =>
                    {
                        var agg = new TelemetryAggregator();
                        var report = agg.Process(["REGION,METER_ID,KWH", "   ", "NCR,M-9,15"]);
                        DevExAssert.Equal(1, report.ValidRowCount, "ValidRowCount");
                        DevExAssert.Equal(0, report.MalformedRowCount, "MalformedRowCount");
                    }),
                    new("T3", "Malformed and negative rows are counted without crashing", "FR-01", () =>
                    {
                        var agg = new TelemetryAggregator();
                        var report = agg.Process(["BAD_ROW", "NCR,M-1,abc", "NCR,M-2,-5", "NCR,M-3,10"]);
                        DevExAssert.Equal(1, report.ValidRowCount, "ValidRowCount");
                        DevExAssert.Equal(3, report.MalformedRowCount, "MalformedRowCount");
                    }),
                    new("T4", "Empty batch returns null TopRegion", "FR-02", () =>
                    {
                        var agg = new TelemetryAggregator();
                        var report = agg.Process([]);
                        DevExAssert.Equal(0, report.ValidRowCount, "ValidRowCount");
                        DevExAssert.True(report.TopRegion is null, "TopRegion should be null");
                    })
                ];
            }
            """,
        SampleRunnerSource: """
            using DevEx.Scenario.Telemetry.Services;

            namespace DevEx.TestHarness;

            public static class ScenarioEntry
            {
                public static void Run()
                {
                    var agg = new TelemetryAggregator();
                    var report = agg.Process([
                        "REGION,METER_ID,KWH",
                        "cebu,M-1,12.5",
                        "CEBU,M-2,7.5",
                        "davao,M-3,30.0"
                    ]);
                    Console.WriteLine($"Valid={report.ValidRowCount}, Malformed={report.MalformedRowCount}, Top={report.TopRegion}");
                }
            }
            """,
        EvaluationCriteria: StandardCriteria,
        RunnerSpec: StandardRunner);

    private static ScenarioTemplateDto BuildAspNetControllerTemplate() => new(
        Id: "csharp-aspnet-controller",
        Name: "ASP.NET Core Controller & Validation Bugfix",
        Summary: "Intermediate ASP.NET Core MVC/API template using Microsoft.AspNetCore.App types (ActionResult, DI contracts) inside the isolated runner.",
        DifficultyLevel: "intermediate",
        RoleTrack: "ASP.NET Core Engineer",
        XpReward: 250,
        EstimatedMinutes: 60,
        RequiredSkills: ["ASP.NET Core MVC", "Dependency Injection", "HTTP Status Codes", "Debugging"],
        CompanyContext: new(
            Name: "SariHub Commerce",
            Location: "Quezon City",
            Industry: "E-Commerce",
            Summary: "SariHub runs an ASP.NET Core API managing coupon redemptions and order checkout totals."),
        TeamContext: new(
            SquadName: "Checkout API Squad",
            LeadRole: "Principal .NET Architect",
            TicketId: "CHK-312",
            SprintGoal: "Fix invalid HTTP status responses and prevent expired coupons from being redeemed."),
        TeamScripts: new(
            PmName: "Camille Ong",
            PmTitle: "Product Delivery Lead",
            LeadName: "Enzo Bautista",
            QaName: "Nina Morales",
            QaTitle: "QA Release Engineer",
            KickoffPm: "Hey, {TicketId} is blocking our promo launch at {CompanyName}. {SprintGoal}",
            KickoffLead: "Hi, I'm Enzo. Check Contracts/CouponContracts.cs and fix Controllers/CouponController.cs — return 404 for unknown codes and 400 for expired codes or invalid subtotals.",
            FirstDraftSaved: "Saw your first save on {TicketId}. Make sure expiry checks compare against `clock.GetUtcNow()`, not `DateTimeOffset.UtcNow`.",
            AllTestsPassedLead: "All coupon endpoint tests passed on {TicketId}. Open a PR when you're ready.",
            BlockedHints:
            [
                new(["404", "notfound", "unknown", "missing"], "When `repository.FindByCode(request.Code)` returns `null`, return `new NotFoundObjectResult(...)`."),
                new(["400", "expired", "badrequest", "clock", "timeprovider"], "Compare `coupon.ExpiresAt <= clock.GetUtcNow()` and `request.Subtotal <= 0m` and return `new BadRequestObjectResult(...)`.")
            ]),
        Overview: "Debug and fix the CouponController endpoint so expired or unknown codes return the proper HTTP status codes and valid codes return the discounted total.",
        FunctionalRequirements:
        [
            new("FR-01", "Coupon Lookup & Expiry", "Return 404 for unknown codes and 400 for expired codes or non-positive order totals.", [
                "Unknown coupon code returns NotFoundObjectResult (HTTP 404).",
                "Expired coupon returns BadRequestObjectResult (HTTP 400)."
            ]),
            new("FR-02", "Discount Calculation", "Apply percentage discount capped at subtotal and return HTTP 200 with final payable total.", [
                "Valid active coupon returns OkObjectResult with computed FinalTotal."
            ])
        ],
        Constraints:
        [
            "Use ASP.NET Core IActionResult / ObjectResult types from Microsoft.AspNetCore.Mvc.",
            "Do not alter ICouponRepository or RedeemRequest contracts."
        ],
        Tasks:
        [
            new("TASK-1", "Fix status codes for missing/expired coupons", "Audit CouponController.Redeem against FR-01.", [
                "HTTP 404 for unknown codes, HTTP 400 for invalid or expired requests."
            ], 3, 1),
            new("TASK-2", "Clamp discount and compute payable total", "Ensure FinalTotal never drops below zero.", [
                "All unit tests pass."
            ], 6, 2)
        ],
        StarterFiles:
        [
            new(
                VirtualPath: "Controllers/CouponController.cs",
                Content: """
                    using DevEx.Scenario.Coupons.Contracts;
                    using Microsoft.AspNetCore.Mvc;

                    namespace DevEx.Scenario.Coupons.Controllers;

                    public sealed class CouponController(ICouponRepository repository, TimeProvider clock)
                    {
                        public IActionResult Redeem(RedeemRequest request)
                        {
                            // TODO (BUG): Validate Subtotal > 0, check null coupon (404), check expiry (400),
                            // and compute percentage discount rounded away from zero.
                            var coupon = repository.FindByCode(request.Code);
                            var discount = coupon is null ? 0m : request.Subtotal * (coupon.PercentOff / 100m);
                            return new OkObjectResult(new RedeemResponse(request.Code, discount, request.Subtotal - discount));
                        }
                    }
                    """,
                IsReadOnly: false,
                IsEntryPoint: true,
                SortOrder: 1),
            new(
                VirtualPath: "Contracts/CouponContracts.cs",
                Content: """
                    namespace DevEx.Scenario.Coupons.Contracts;

                    public sealed record CouponRecord(string Code, decimal PercentOff, DateTimeOffset ExpiresAt);
                    public sealed record RedeemRequest(string Code, decimal Subtotal);
                    public sealed record RedeemResponse(string Code, decimal Discount, decimal FinalTotal);

                    public interface ICouponRepository
                    {
                        CouponRecord? FindByCode(string code);
                    }
                    """,
                IsReadOnly: true,
                IsEntryPoint: false,
                SortOrder: 2)
        ],
        TestSuiteSource: """
            using DevEx.Scenario.Coupons.Contracts;
            using DevEx.Scenario.Coupons.Controllers;
            using Microsoft.AspNetCore.Mvc;

            namespace DevEx.TestHarness;

            public static class ScenarioTests
            {
                private sealed class StubRepo(params CouponRecord[] items) : ICouponRepository
                {
                    public CouponRecord? FindByCode(string code) =>
                        items.FirstOrDefault(i => string.Equals(i.Code, code?.Trim(), StringComparison.OrdinalIgnoreCase));
                }

                private sealed class FixedClock(DateTimeOffset now) : TimeProvider
                {
                    public override DateTimeOffset GetUtcNow() => now;
                }

                public static IReadOnlyList<DevExTestCase> GetTests() =>
                [
                    new("T1", "Unknown coupon returns 404 NotFound", "FR-01", () =>
                    {
                        var ctrl = new CouponController(new StubRepo(), new FixedClock(DateTimeOffset.Parse("2026-06-01T00:00:00Z")));
                        var result = ctrl.Redeem(new RedeemRequest("NOPE", 500m));
                        DevExAssert.IsType<NotFoundObjectResult>(result, "Result");
                    }),
                    new("T2", "Expired coupon returns 400 BadRequest", "FR-01", () =>
                    {
                        var repo = new StubRepo(new CouponRecord("OLD10", 10m, DateTimeOffset.Parse("2026-05-01T00:00:00Z")));
                        var ctrl = new CouponController(repo, new FixedClock(DateTimeOffset.Parse("2026-06-01T00:00:00Z")));
                        var result = ctrl.Redeem(new RedeemRequest("OLD10", 500m));
                        DevExAssert.IsType<BadRequestObjectResult>(result, "Result");
                    }),
                    new("T3", "Non-positive subtotal returns 400 BadRequest", "FR-01", () =>
                    {
                        var repo = new StubRepo(new CouponRecord("SAVE20", 20m, DateTimeOffset.Parse("2026-12-01T00:00:00Z")));
                        var ctrl = new CouponController(repo, new FixedClock(DateTimeOffset.Parse("2026-06-01T00:00:00Z")));
                        var result = ctrl.Redeem(new RedeemRequest("SAVE20", 0m));
                        DevExAssert.IsType<BadRequestObjectResult>(result, "Result");
                    }),
                    new("T4", "Active coupon returns 200 OK with discounted total", "FR-02", () =>
                    {
                        var repo = new StubRepo(new CouponRecord("SAVE20", 20m, DateTimeOffset.Parse("2026-12-01T00:00:00Z")));
                        var ctrl = new CouponController(repo, new FixedClock(DateTimeOffset.Parse("2026-06-01T00:00:00Z")));
                        var ok = DevExAssert.IsType<OkObjectResult>(ctrl.Redeem(new RedeemRequest("SAVE20", 500m)), "Result");
                        var payload = DevExAssert.IsType<RedeemResponse>(ok.Value!, "Payload");
                        DevExAssert.Equal(100.00m, payload.Discount, "Discount");
                        DevExAssert.Equal(400.00m, payload.FinalTotal, "FinalTotal");
                    })
                ];
            }
            """,
        SampleRunnerSource: """
            using DevEx.Scenario.Coupons.Contracts;
            using DevEx.Scenario.Coupons.Controllers;
            using Microsoft.AspNetCore.Mvc;

            namespace DevEx.TestHarness;

            public static class ScenarioEntry
            {
                private sealed class DemoRepo : ICouponRepository
                {
                    public CouponRecord? FindByCode(string code) =>
                        code == "WELCOME15" ? new CouponRecord("WELCOME15", 15m, DateTimeOffset.UtcNow.AddDays(30)) : null;
                }

                public static void Run()
                {
                    var ctrl = new CouponController(new DemoRepo(), TimeProvider.System);
                    var res = ctrl.Redeem(new RedeemRequest("WELCOME15", 1000m));
                    Console.WriteLine($"Redeem result: {res.GetType().Name}");
                }
            }
            """,
        EvaluationCriteria: StandardCriteria,
        RunnerSpec: StandardRunner);

    private static ScenarioTemplateDto BuildAsyncConcurrencyTemplate() => new(
        Id: "csharp-async-concurrency",
        Name: "Async & Concurrency Reservation Guard",
        Summary: "Advanced template focusing on thread-safety, SemaphoreSlim locking, idempotency keys, and async/await under concurrent load.",
        DifficultyLevel: "advanced",
        RoleTrack: "Senior .NET Backend Engineer",
        XpReward: 500,
        EstimatedMinutes: 90,
        RequiredSkills: ["Async/Await", "Concurrency Control", "Idempotency", "Thread Safety"],
        CompanyContext: new(
            Name: "KioskPass Live",
            Location: "BGC, Taguig",
            Industry: "Ticketing & Events",
            Summary: "KioskPass handles flash-sale seat reservations where hundreds of concurrent API requests compete for limited inventory."),
        TeamContext: new(
            SquadName: "High-Throughput Platform Squad",
            LeadRole: "Staff Systems Engineer",
            TicketId: "PASS-409",
            SprintGoal: "Eliminate overselling race conditions and enforce idempotent reservation keys under parallel traffic."),
        TeamScripts: new(
            PmName: "Anton Del Rosario",
            PmTitle: "Engineering Program Manager",
            LeadName: "Dr. Sofia Pascual",
            QaName: "Liam Mercado",
            QaTitle: "Performance & QA Engineer",
            KickoffPm: "Hey, {TicketId} is top priority before the flash sale at {CompanyName}. {SprintGoal}",
            KickoffLead: "Hi, I'm Sofia. Review Models/ReservationModels.cs and synchronize Services/SeatReservationService.cs with SemaphoreSlim, idempotency caching, and CancellationToken support.",
            FirstDraftSaved: "Saw your first save on {TicketId}. Always release the SemaphoreSlim inside a `finally` block.",
            AllTestsPassedLead: "All concurrency and idempotency tests are green on {TicketId}. Ready for PR review.",
            BlockedHints:
            [
                new(["race", "oversell", "semaphore", "lock", "concurrent"], "Use `private readonly SemaphoreSlim _gate = new(1, 1);` with `await _gate.WaitAsync(ct)` and `try { ... } finally { _gate.Release(); }`."),
                new(["idempoten", "duplicate", "replay", "key"], "Store processed outcomes in a dictionary keyed by `request.IdempotencyKey` and return the cached `ReservationOutcome` before checking stock."),
                new(["cancel", "token", "operationcanceled"], "Call `ct.ThrowIfCancellationRequested()` and pass `ct` to `_gate.WaitAsync(ct)`.")
            ]),
        Overview: "Fix the in-memory SeatReservationService so concurrent calls never oversell remaining seats and repeated idempotency keys return the original reservation outcome.",
        FunctionalRequirements:
        [
            new("FR-01", "Atomic Stock Decrement", "Ensure concurrent reservations never allocate more than TotalSeats.", [
                "Total confirmed seats across parallel requests never exceed capacity.",
                "Requests exceeding remaining capacity return Confirmed = false."
            ]),
            new("FR-02", "Idempotency & Cancellation", "Replay the exact outcome for duplicate IdempotencyKey values and honor CancellationToken.", [
                "Duplicate IdempotencyKey does not decrement stock twice.",
                "Canceled token throws OperationCanceledException."
            ])
        ],
        Constraints:
        [
            "Use async-compatible synchronization (SemaphoreSlim) and never block threads with lock across await.",
            "Do not alter ReservationRequest or ReservationOutcome signatures."
        ],
        Tasks:
        [
            new("TASK-1", "Synchronize reservation critical section", "Guard inventory checks and decrements with SemaphoreSlim.", [
                "Concurrent burst test passes without overselling."
            ], 4, 1),
            new("TASK-2", "Add idempotency replay cache", "Return prior ReservationOutcome when the same key is submitted again.", [
                "Duplicate idempotency test passes."
            ], 8, 2)
        ],
        StarterFiles:
        [
            new(
                VirtualPath: "Services/SeatReservationService.cs",
                Content: """
                    using DevEx.Scenario.Tickets.Models;

                    namespace DevEx.Scenario.Tickets.Services;

                    public sealed class SeatReservationService(int initialSeats)
                    {
                        private int _availableSeats = initialSeats;

                        public int AvailableSeats => _availableSeats;

                        public async Task<ReservationOutcome> ReserveAsync(ReservationRequest request, CancellationToken ct = default)
                        {
                            // TODO (BUG): Synchronize concurrent access, enforce IdempotencyKey replay, and honor CancellationToken.
                            if (request.Quantity <= 0 || request.Quantity > _availableSeats)
                            {
                                return new ReservationOutcome(request.IdempotencyKey, false, _availableSeats);
                            }

                            await Task.Yield();
                            _availableSeats -= request.Quantity;
                            return new ReservationOutcome(request.IdempotencyKey, true, _availableSeats);
                        }
                    }
                    """,
                IsReadOnly: false,
                IsEntryPoint: true,
                SortOrder: 1),
            new(
                VirtualPath: "Models/ReservationModels.cs",
                Content: """
                    namespace DevEx.Scenario.Tickets.Models;

                    public sealed record ReservationRequest(string IdempotencyKey, string CustomerId, int Quantity);
                    public sealed record ReservationOutcome(string IdempotencyKey, bool Confirmed, int RemainingSeats);
                    """,
                IsReadOnly: true,
                IsEntryPoint: false,
                SortOrder: 2)
        ],
        TestSuiteSource: """
            using DevEx.Scenario.Tickets.Models;
            using DevEx.Scenario.Tickets.Services;

            namespace DevEx.TestHarness;

            public static class ScenarioTests
            {
                public static IReadOnlyList<DevExTestCase> GetTests() =>
                [
                    new("T1", "Concurrent burst never oversells seat capacity", "FR-01", () =>
                    {
                        var svc = new SeatReservationService(5);
                        var tasks = Enumerable.Range(1, 20)
                            .Select(i => Task.Run(() => svc.ReserveAsync(new ReservationRequest($"KEY-{i}", $"USER-{i}", 1))))
                            .ToArray();
                        var results = Task.WhenAll(tasks).GetAwaiter().GetResult();
                        DevExAssert.Equal(5, results.Count(r => r.Confirmed), "Confirmed count");
                        DevExAssert.Equal(0, svc.AvailableSeats, "Remaining seats");
                    }),
                    new("T2", "Duplicate idempotency key replays confirmation without double decrement", "FR-02", () =>
                    {
                        var svc = new SeatReservationService(5);
                        var first = svc.ReserveAsync(new ReservationRequest("DUP-1", "U1", 2)).GetAwaiter().GetResult();
                        var second = svc.ReserveAsync(new ReservationRequest("DUP-1", "U1", 2)).GetAwaiter().GetResult();
                        DevExAssert.True(first.Confirmed && second.Confirmed, "Both calls return confirmed");
                        DevExAssert.Equal(3, svc.AvailableSeats, "Seats decremented once");
                    }),
                    new("T3", "Canceled token throws OperationCanceledException", "FR-02", () =>
                    {
                        var svc = new SeatReservationService(5);
                        using var cts = new CancellationTokenSource();
                        cts.Cancel();
                        DevExAssert.Throws<OperationCanceledException>(() =>
                            svc.ReserveAsync(new ReservationRequest("C-1", "U1", 1), cts.Token).GetAwaiter().GetResult());
                    })
                ];
            }
            """,
        SampleRunnerSource: """
            using DevEx.Scenario.Tickets.Models;
            using DevEx.Scenario.Tickets.Services;

            namespace DevEx.TestHarness;

            public static class ScenarioEntry
            {
                public static void Run()
                {
                    var svc = new SeatReservationService(3);
                    var r1 = svc.ReserveAsync(new ReservationRequest("REQ-1", "USER-1", 2)).GetAwaiter().GetResult();
                    Console.WriteLine($"REQ-1 Confirmed={r1.Confirmed}, Remaining={r1.RemainingSeats}");
                }
            }
            """,
        EvaluationCriteria: StandardCriteria,
        RunnerSpec: StandardRunner);
}
