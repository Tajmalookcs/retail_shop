using Shop.Core.Models;

namespace Shop.Data.Sync;

/// <summary>What is shared between a shop's devices through Google Drive, and in which order it is applied.</summary>
public static class SyncRules
{
    /// <summary>
    /// Settings that belong to the whole shop. Everything else in the Settings table stays on its device:
    /// licence and trial, printer, counter name and invoice prefix, number counters and sync state.
    /// </summary>
    public static readonly IReadOnlySet<string> SharedSettings = new HashSet<string>(StringComparer.Ordinal)
    {
        "ShopName", "BusinessActivity", "OwnerName", "Address", "City", "Email", "Phone",
        "Ntn", "Strn", "Province", "ReceiptFooter",
        "FbrEnvironment", "SandboxToken", "ProductionToken",
        "DealerName", "DealerPhone", "DealerEmail"
    };

    public static bool IsShared(string key) => SharedSettings.Contains(key);

    /// <summary>Every synced record type, parents before the records that point to them.</summary>
    public static readonly Type[] EntityOrder =
    {
        typeof(Category), typeof(Account), typeof(Customer), typeof(Supplier), typeof(Employee), typeof(User),
        typeof(Product), typeof(Purchase), typeof(Sale), typeof(SaleItem), typeof(SaleReturn),
        typeof(StockMovement), typeof(CustomerPayment), typeof(SupplierPayment), typeof(MoneyEntry),
        typeof(Expense), typeof(CashClosing)
    };

    public static Type? EntityType(string name) => EntityOrder.FirstOrDefault(t => t.Name == name);

    /// <summary>Local-only setting keys the sync engine uses for its own state.</summary>
    public const string KeyEnabled = "Sync.Enabled";
    public const string KeyShopId = "Sync.ShopId";
    public const string KeyLastPull = "Sync.LastPull";
    public const string KeyLastDeviceUpdate = "Sync.LastDeviceUpdate";
    public const string KeyLastCleanup = "Sync.LastCleanup";
}
