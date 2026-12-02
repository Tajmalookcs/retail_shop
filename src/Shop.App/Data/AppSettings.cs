using Shop.Core.Models;
using Shop.Data;

namespace Shop.App.Data;

/// <summary>Shop and device settings, saved in the database's Settings table.</summary>
public static class AppSettings
{
    private static readonly Dictionary<string, string> Values = new();

    public static void Load(ShopDbContext db)
    {
        Values.Clear();
        foreach (var s in db.Settings.ToList()) Values[s.Key] = s.Value;
    }

    internal static string Get(string key, string fallback = "") => Values.TryGetValue(key, out var v) ? v : fallback;

    private static void Put(ShopDbContext db, string key, string value)
    {
        Values[key] = value;
        var row = db.Settings.Find(key);
        if (row == null) db.Settings.Add(new Setting { Key = key, Value = value });
        else row.Value = value;
    }

    /// <summary>Saves several settings at once.</summary>
    public static void Save(IDictionary<string, string> changes)
    {
        using var db = Db.Open();
        foreach (var (k, v) in changes) Put(db, k, v);
        db.SaveChanges();
    }

    // ---- Shop
    public static string ShopName => Get("ShopName", "My Shop");
    public static string BusinessActivity => Get("BusinessActivity");
    public static string OwnerName => Get("OwnerName");

    /// <summary>Window title (PC): the business name, or "Retail Shop" before setup.</summary>
    public static string WindowTitle => Get("ShopName").Trim().Length > 0 ? Get("ShopName").Trim() : "Retail Shop";

    /// <summary>Shows the business name at the top of the window (after setup or a name change).</summary>
    public static void UpdateWindowTitle()
    {
        var window = Application.Current?.Windows.FirstOrDefault();
        if (window != null) window.Title = WindowTitle;
    }

    /// <summary>Line under the shop name in the side menu: business activity (+ counter name with several counters).</summary>
    public static string MenuSubtitle => string.Join(" · ",
        new[] { BusinessActivity, MultiCounter ? CounterName : "" }.Where(x => x.Trim().Length > 0));
    public static string Address => Get("Address");
    public static string City => Get("City");
    public static string Email => Get("Email");
    public static string Phone => Get("Phone");
    public static string Ntn => Get("Ntn");
    public static string Strn => Get("Strn");
    public static string Province => Get("Province", "Punjab");
    public static string ReceiptFooter => Get("ReceiptFooter", "Thank you for shopping!");

    public static string LogoInitials =>
        string.Concat(ShopName.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries).Take(2)
            .Select(w => char.ToUpperInvariant(w[0])));

    // ---- Counters
    public static bool MultiCounter => Get("MultiCounter") == "1";
    public static string CounterName => Get("CounterName", "Main Counter");
    public static bool IsMainCounter => !MultiCounter || Get("IsMainCounter", "1") == "1";
    /// <summary>Prefix for this device's invoice numbers (C1 = PC counter 1, A1 = Android 1).</summary>
    public static string CounterCode => Get("CounterCode", DeviceInfo.Platform == DevicePlatform.Android ? "A1" : "C1");
    public static string SaleMenuTitle => MultiCounter ? $"Sale – {CounterName}" : "Sale (POS)";

    // ---- FBR (on only when a token is entered for the chosen environment)
    public static string FbrEnvironment => Get("FbrEnvironment", "Sandbox");
    public static string SandboxToken => Get("SandboxToken");
    public static string ProductionToken => Get("ProductionToken");
    public static bool FbrOn => !string.IsNullOrWhiteSpace(FbrEnvironment == "Production" ? ProductionToken : SandboxToken);

    // ---- Receipt printer
    /// <summary>Windows printer name, or Bluetooth address on Android.</summary>
    public static string PrinterId => Get("PrinterId");
    public static string PrinterName => Get("PrinterName");
    public static int PaperWidth => Get("PaperWidth", "80") == "58" ? 58 : 80;
    public static bool PrintAfterSale => Get("PrintAfterSale") == "1";

    // ---- Numbering
    /// <summary>Reserves the next number of a series (stored per device).</summary>
    public static int Next(ShopDbContext db, string series)
    {
        var key = "Next" + series;
        var n = int.TryParse(Get(key, "1"), out var v) ? v : 1;
        Put(db, key, (n + 1).ToString());
        return n;
    }

    public static string PeekInvoiceNo() =>
        $"{CounterCode}-{(int.TryParse(Get("NextInvoice", "1"), out var v) ? v : 1):0000}";
}
