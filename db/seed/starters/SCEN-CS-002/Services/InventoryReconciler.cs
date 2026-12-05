using KahaLogistics.Inventory.Models;

namespace KahaLogistics.Inventory.Services;

public class InventoryReconciler
{
    public ReconciliationReport Reconcile(IEnumerable<string> rawLines)
    {
        // TODO (KAHA-218):
        // 1. Parse TIMESTAMP|SKU|ACTION|QUANTITY (INBOUND, OUTBOUND, ADJUSTMENT).
        // 2. Collect malformed rows in ParsingErrors without aborting batch processing.
        // 3. Reconcile stock sequentially in-memory.
        // 4. Block OUTBOUND rows causing negative inventory and log InsufficientStockAlert.
        // 5. Use LINQ to return top 3 SKUs by outbound volume and all SKUs ending below 10 units.
        throw new NotImplementedException("Implement inventory reconciliation.");
    }
}
