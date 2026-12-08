namespace KahaLogistics.Inventory.Models;

public enum InventoryAction
{
    INBOUND,
    OUTBOUND,
    ADJUSTMENT
}

public record ReconciliationReport(
    IReadOnlyDictionary<string, int> FinalStockBySku,
    IReadOnlyList<string> ParsingErrors,
    IReadOnlyList<string> InsufficientStockAlerts,
    IReadOnlyList<string> Top3OutboundSkus,
    IReadOnlyList<string> LowStockSkus
);
