using KahaLogistics.Inventory.Models;

namespace KahaLogistics.Inventory.Services;

public class InventoryReconciler
{
    public ReconciliationReport Reconcile(IEnumerable<string> rawLines)
    {
        // DEFECT HUNT (KAHA-218):
        // This batch reconciler compiles, but crashes on bad data and misreports analytics!
        // Review the Quest Objectives and fix all defects so every unit test passes.

        var stock = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var outboundVolume = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        var parsingErrors = new List<string>();
        var insufficientAlerts = new List<string>();

        foreach (var rawLine in rawLines)
        {
            if (string.IsNullOrWhiteSpace(rawLine))
            {
                continue;
            }

            // Bug 1: No validation for malformed rows — throws instead of recording in parsingErrors
            var parts = rawLine.Split('|');
            var sku = parts[1].Trim();
            var action = Enum.Parse<InventoryAction>(parts[2].Trim(), ignoreCase: true);
            var quantity = int.Parse(parts[3].Trim());

            stock.TryGetValue(sku, out var current);

            switch (action)
            {
                case InventoryAction.INBOUND:
                    stock[sku] = current + quantity;
                    break;

                case InventoryAction.OUTBOUND:
                    // Bug 2: Allows negative inventory instead of blocking and logging an alert
                    stock[sku] = current - quantity;
                    outboundVolume[sku] = outboundVolume.GetValueOrDefault(sku) + quantity;
                    break;

                case InventoryAction.ADJUSTMENT:
                    stock[sku] = current + quantity;
                    break;
            }
        }

        // Bug 3: Sorts ascending instead of descending by outbound volume
        var top3Outbound = outboundVolume
            .OrderBy(kv => kv.Value)
            .ThenBy(kv => kv.Key, StringComparer.Ordinal)
            .Take(3)
            .Select(kv => kv.Key)
            .ToList();

        // Bug 4: Off-by-one threshold (includes SKUs with exactly 10 units instead of strictly < 10)
        var lowStock = stock
            .Where(kv => kv.Value <= 10)
            .OrderBy(kv => kv.Key, StringComparer.Ordinal)
            .Select(kv => kv.Key)
            .ToList();

        return new ReconciliationReport(
            stock,
            parsingErrors,
            insufficientAlerts,
            top3Outbound,
            lowStock);
    }
}
