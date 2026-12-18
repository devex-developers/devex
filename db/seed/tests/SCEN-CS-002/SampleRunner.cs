using KahaLogistics.Inventory.Services;

namespace DevEx.TestHarness;

public static class ScenarioEntry
{
    public static void Run()
    {
        var reconciler = new InventoryReconciler();
        var sampleLines = new[]
        {
            "2026-12-01T08:00:00Z|SKU-100|INBOUND|20",
            "2026-12-01T08:05:00Z|SKU-200|INBOUND|10",
            "2026-12-01T08:10:00Z|SKU-100|OUTBOUND|12"
        };

        var report = reconciler.Reconcile(sampleLines);
        Console.WriteLine("=== KahaLogistics Sample Reconciliation ===");
        foreach (var kv in report.FinalStockBySku)
        {
            Console.WriteLine($"  {kv.Key}: {kv.Value} units");
        }
        Console.WriteLine($"Parsing errors: {report.ParsingErrors.Count}");
        Console.WriteLine($"Insufficient stock alerts: {report.InsufficientStockAlerts.Count}");
        Console.WriteLine($"Top 3 outbound: {string.Join(", ", report.Top3OutboundSkus)}");
        Console.WriteLine($"Low stock (<10): {string.Join(", ", report.LowStockSkus)}");
    }
}
