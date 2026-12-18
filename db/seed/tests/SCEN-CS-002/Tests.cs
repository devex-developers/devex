using KahaLogistics.Inventory.Models;
using KahaLogistics.Inventory.Services;

namespace DevEx.TestHarness;

public static class ScenarioTests
{
    public static IReadOnlyList<DevExTestCase> GetTests() =>
    [
        new(
            "T1",
            "Valid INBOUND and OUTBOUND rows reconcile final stock",
            "FR-01",
            () =>
            {
                var reconciler = new InventoryReconciler();
                var report = reconciler.Reconcile([
                    "2026-12-01T08:00:00Z|SKU-A|INBOUND|50",
                    "2026-12-01T09:00:00Z|SKU-A|OUTBOUND|20"
                ]);
                DevExAssert.Equal(30, report.FinalStockBySku["SKU-A"], "SKU-A stock");
                DevExAssert.Equal(0, report.ParsingErrors.Count, "ParsingErrors count");
            }),

        new(
            "T2",
            "ADJUSTMENT action updates stock sequentially",
            "FR-02",
            () =>
            {
                var reconciler = new InventoryReconciler();
                var report = reconciler.Reconcile([
                    "2026-12-01T08:00:00Z|SKU-B|INBOUND|15",
                    "2026-12-01T08:30:00Z|SKU-B|ADJUSTMENT|-3"
                ]);
                DevExAssert.Equal(12, report.FinalStockBySku["SKU-B"], "SKU-B stock after adjustment");
            }),

        new(
            "T3",
            "Malformed rows are recorded in ParsingErrors without aborting batch",
            "FR-01",
            () =>
            {
                var reconciler = new InventoryReconciler();
                var report = reconciler.Reconcile([
                    "2026-12-01T08:00:00Z|SKU-A|INBOUND|25",
                    "CORRUPT_ROW_WITHOUT_PIPES",
                    "2026-12-01T08:15:00Z|SKU-A|UNKNOWN_OP|5",
                    "2026-12-01T08:20:00Z|SKU-A|INBOUND|not-a-number",
                    "2026-12-01T08:30:00Z|SKU-A|OUTBOUND|5"
                ]);
                DevExAssert.Equal(20, report.FinalStockBySku["SKU-A"], "Valid rows still processed");
                DevExAssert.Equal(3, report.ParsingErrors.Count, "All 3 malformed rows logged");
            }),

        new(
            "T4",
            "OUTBOUND exceeding available stock is blocked and logged as alert",
            "FR-02",
            () =>
            {
                var reconciler = new InventoryReconciler();
                var report = reconciler.Reconcile([
                    "2026-12-01T08:00:00Z|SKU-C|INBOUND|10",
                    "2026-12-01T09:00:00Z|SKU-C|OUTBOUND|15",
                    "2026-12-01T10:00:00Z|SKU-C|OUTBOUND|4"
                ]);
                DevExAssert.Equal(6, report.FinalStockBySku["SKU-C"], "Stock stays non-negative and processes next valid outbound");
                DevExAssert.Equal(1, report.InsufficientStockAlerts.Count, "InsufficientStockAlerts count");
            }),

        new(
            "T5",
            "Top 3 outbound SKUs are ordered from highest to lowest volume",
            "FR-03",
            () =>
            {
                var reconciler = new InventoryReconciler();
                var report = reconciler.Reconcile([
                    "2026-12-01T08:00:00Z|SKU-1|INBOUND|100",
                    "2026-12-01T08:00:00Z|SKU-2|INBOUND|100",
                    "2026-12-01T08:00:00Z|SKU-3|INBOUND|100",
                    "2026-12-01T08:00:00Z|SKU-4|INBOUND|100",
                    "2026-12-01T09:00:00Z|SKU-1|OUTBOUND|10",
                    "2026-12-01T09:05:00Z|SKU-2|OUTBOUND|45",
                    "2026-12-01T09:10:00Z|SKU-3|OUTBOUND|25",
                    "2026-12-01T09:15:00Z|SKU-4|OUTBOUND|60"
                ]);
                DevExAssert.SequenceEqual(["SKU-4", "SKU-2", "SKU-3"], report.Top3OutboundSkus, "Top3OutboundSkus");
            }),

        new(
            "T6",
            "LowStockSkus only includes SKUs strictly below 10 units",
            "FR-03",
            () =>
            {
                var reconciler = new InventoryReconciler();
                var report = reconciler.Reconcile([
                    "2026-12-01T08:00:00Z|SKU-EXACT10|INBOUND|10",
                    "2026-12-01T08:00:00Z|SKU-LOW9|INBOUND|9",
                    "2026-12-01T08:00:00Z|SKU-HIGH20|INBOUND|20"
                ]);
                DevExAssert.SequenceEqual(["SKU-LOW9"], report.LowStockSkus, "LowStockSkus (< 10)");
            })
    ];
}
