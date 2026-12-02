using Shop.Core.Models;
using Shop.Data;

namespace Shop.App.Data;

/// <summary>Opens the local SQLite database (one file per device, in the app's private folder).</summary>
public static class Db
{
    public static string FilePath => Path.Combine(FileSystem.AppDataDirectory, "shop.db");

    /// <summary>Unique id of this device, stamped on every record it creates (for sync).</summary>
    public static string DeviceId { get; private set; } = "";

    public static ShopDbContext Open() => ShopDbContext.CreateSqlite(FilePath, DeviceId);

    /// <summary>Creates the database on first run and loads settings. Call once at start-up.</summary>
    public static void Init()
    {
        DeviceId = Preferences.Default.Get("device_id", "");
        if (DeviceId.Length == 0)
        {
            DeviceId = Guid.NewGuid().ToString("N");
            Preferences.Default.Set("device_id", DeviceId);
        }

        using var db = Open();
        db.Database.EnsureCreated();
        // Add any tables/columns that a newer app version needs, keeping existing data.
        SchemaUpgrade.Upgrade(db);

        // Every shop has cash in hand and petty cash.
        if (!db.Accounts.Any(a => a.Kind == AccountKinds.Cash))
            db.Accounts.Add(new Account { Name = "Cash in hand", Kind = AccountKinds.Cash });
        if (!db.Accounts.Any(a => a.Kind == AccountKinds.Petty))
            db.Accounts.Add(new Account { Name = "Petty cash", Kind = AccountKinds.Petty });
        db.SaveChanges();

        AppSettings.Load(db);
    }
}
