using Microsoft.EntityFrameworkCore;
using Shop.Core.Models;
using Shop.Data;
using Shop.Data.Sync;

// Automatic sync test (runs on GitHub, see .github/workflows/sync-check.yml).
// A PC and a phone (and later a second phone) share a pretend Google Drive folder kept in memory.

var dir = Path.Combine(Path.GetTempPath(), "synccheck-" + Guid.NewGuid().ToString("N"));
Directory.CreateDirectory(dir);
var drive = new MemoryStore();
var failures = 0;

void Check(bool ok, string what)
{
    Console.WriteLine($"{(ok ? "PASS" : "FAIL")}  {what}");
    if (!ok) failures++;
}

Device NewDevice(string name, string platform)
{
    var id = Guid.NewGuid().ToString("N");
    var path = Path.Combine(dir, name + ".db");
    ShopDbContext Open() => ShopDbContext.CreateSqlite(path, id);
    using (var db = Open())
    {
        db.Database.EnsureCreated();
        SchemaUpgrade.Upgrade(db);
        // Same start as the app (Db.Init): cash in hand and petty cash with new random ids.
        db.Accounts.Add(new Account { Name = "Cash in hand", Kind = AccountKinds.Cash });
        db.Accounts.Add(new Account { Name = "Petty cash", Kind = AccountKinds.Petty });
        db.SaveChanges();
    }
    return new Device(name, id, platform, Open, new SyncEngine(Open, drive, id));
}

decimal Stock(Device d, Guid productId) { using var db = d.Open(); return db.StockMovements.Where(m => m.ProductId == productId).Sum(m => m.Quantity); }
decimal Cash(Device d) { using var db = d.Open(); var acc = db.Accounts.First(a => a.Kind == AccountKinds.Cash); return acc.OpeningBalance + db.MoneyEntries.Where(m => m.AccountId == acc.Id).Sum(m => m.Amount); }
string Setting(Device d, string key) { using var db = d.Open(); return db.Settings.Find(key)?.Value ?? ""; }
void Wait() => Thread.Sleep(30); // so "newest change wins" has different time stamps

// ---- 0. Every record type of the database is synced
using (var probe = NewDevice("probe", "Windows").Open())
{
    var modelTypes = probe.Model.GetEntityTypes().Select(t => t.ClrType).Where(t => typeof(BaseEntity).IsAssignableFrom(t)).ToHashSet();
    Check(modelTypes.SetEquals(SyncRules.EntityOrder), $"all {modelTypes.Count} record types are in the sync list");
}

// ---- 1. PC: set up the shop, then turn sync on (first device)
var pc = NewDevice("pc", "Windows");
Guid riceId, customerId, adminId;
using (var db = pc.Open())
{
    var admin = new User { Username = "admin", DisplayName = "Owner", Role = Roles.Admin, PasswordHash = "h", PasswordSalt = "s" };
    db.Users.Add(admin);
    var rice = new Product { Name = "Basmati Rice 5kg", SalePrice = 1500, CostPrice = 1200 };
    db.Products.Add(rice);
    db.StockMovements.Add(new StockMovement { ProductId = rice.Id, Quantity = 20, Type = StockMovementType.Opening });
    var cust = new Customer { Name = "Ali", OpeningBalance = 500 };
    db.Customers.Add(cust);
    db.Settings.Add(new Setting { Key = "ShopName", Value = "Al Fareed 1" });
    db.Settings.Add(new Setting { Key = "CounterCode", Value = "C1" });
    db.Settings.Add(new Setting { Key = "PrinterName", Value = "PC printer" });
    db.SaveChanges();
    riceId = rice.Id; customerId = cust.Id; adminId = admin.Id;
}
await pc.Engine.CreateShopAsync("Al Fareed 1", new SyncDevice { Name = "Main Counter · PC", Platform = "Windows", Prefix = "C1" });
var shop = await pc.Engine.FindShopAsync();
Check(shop != null && shop.Info.ShopName == "Al Fareed 1" && shop.Devices.Count == 1, "PC created the shop on Drive with itself as device");
Check(pc.Engine.PendingCount() == 0, "PC has nothing left to send after the first upload");

// ---- 2. Phone: has its own test data, joins the shop (its data is replaced)
var phone = NewDevice("phone", "Android");
using (var db = phone.Open())
{
    db.Users.Add(new User { Username = "test", Role = Roles.Admin });
    db.Products.Add(new Product { Name = "Phone test product" });
    db.Settings.Add(new Setting { Key = "ShopName", Value = "Test Shop" });
    db.Settings.Add(new Setting { Key = "PrinterName", Value = "Phone BT printer" });
    db.SaveChanges();
}
Check(phone.Engine.LocalHasData(), "phone is seen as 'already has its own data'");
var prefix = await phone.Engine.JoinAsync(shop!, new SyncDevice { Name = "Android 1", Platform = "Android" }, "A1");
using (var db = phone.Open())
{
    Check(prefix == "A1", $"phone got invoice prefix A1 (got {prefix})");
    Check(db.Products.Count() == 1 && db.Products.First().Name == "Basmati Rice 5kg", "phone's own test product is gone, shop product is there");
    Check(db.Users.Count() == 1 && db.Users.First().Username == "admin", "phone has the shop's Admin login");
    Check(db.Accounts.Count() == 2, $"phone has exactly 2 accounts, no duplicate Cash in hand (has {db.Accounts.Count()})");
    Check(Setting(phone, "ShopName") == "Al Fareed 1", "business name came from the shop");
    Check(Setting(phone, "PrinterName") == "Phone BT printer", "phone kept its own printer setting");
    Check(Setting(phone, "NextInvoice") == "1", "phone's next invoice number starts at A1-0001");
}
Check(Stock(phone, riceId) == 20, "phone sees the opening stock (20)");

// ---- 3. Sales on both devices, stock in on the PC
Guid phoneCash;
using (var db = phone.Open()) phoneCash = db.Accounts.First(a => a.Kind == AccountKinds.Cash).Id;
using (var db = phone.Open())
{
    var sale = new Sale { InvoiceNo = "A1-0001", Total = 3000, Cost = 2400 };
    sale.Items.Add(new SaleItem { SaleId = sale.Id, ProductId = riceId, ProductName = "Basmati Rice 5kg", Quantity = 2, UnitPrice = 1500, LineTotal = 3000 });
    db.Sales.Add(sale);
    db.StockMovements.Add(new StockMovement { ProductId = riceId, Quantity = -2, Type = StockMovementType.Sale, ReferenceId = sale.Id });
    db.MoneyEntries.Add(new MoneyEntry { AccountId = phoneCash, Amount = 3000, Source = "Sale", ReferenceId = sale.Id });
    db.SaveChanges();
}
using (var db = pc.Open())
{
    var cash = db.Accounts.First(a => a.Kind == AccountKinds.Cash).Id;
    var sale = new Sale { InvoiceNo = "C1-0001", Total = 1500, Cost = 1200 };
    sale.Items.Add(new SaleItem { SaleId = sale.Id, ProductId = riceId, ProductName = "Basmati Rice 5kg", Quantity = 1, UnitPrice = 1500, LineTotal = 1500 });
    db.Sales.Add(sale);
    db.StockMovements.Add(new StockMovement { ProductId = riceId, Quantity = -1, Type = StockMovementType.Sale, ReferenceId = sale.Id });
    db.StockMovements.Add(new StockMovement { ProductId = riceId, Quantity = 10, Type = StockMovementType.Purchase });
    db.MoneyEntries.Add(new MoneyEntry { AccountId = cash, Amount = 1500, Source = "Sale", ReferenceId = sale.Id });
    db.SaveChanges();
}
var me = new SyncDevice { Name = "Main Counter · PC", Platform = "Windows", Prefix = "C1" };
var mePhone = new SyncDevice { Name = "Android 1", Platform = "Android", Prefix = "A1" };
await phone.Engine.SyncAsync(mePhone);
await pc.Engine.SyncAsync(me);
await phone.Engine.SyncAsync(mePhone);
Check(Stock(pc, riceId) == 27 && Stock(phone, riceId) == 27, $"stock adds up on both: 20 − 2 − 1 + 10 = 27 (PC {Stock(pc, riceId)}, phone {Stock(phone, riceId)})");
Check(Cash(pc) == 4500 && Cash(phone) == 4500, $"cash in hand is the same on both: 4,500 (PC {Cash(pc)}, phone {Cash(phone)})");
using (var a = pc.Open())
using (var b = phone.Open())
{
    Check(a.Sales.Count() == 2 && b.Sales.Count() == 2, "both devices have both bills");
    Check(a.SaleItems.Count() == 2 && b.SaleItems.Count() == 2, "both devices have both bill lines");
}

// ---- 4. Same product edited on both: the newest edit wins
using (var db = pc.Open()) { db.Products.Find(riceId)!.SalePrice = 1550; db.SaveChanges(); }
Wait();
using (var db = phone.Open()) { db.Products.Find(riceId)!.SalePrice = 1600; db.SaveChanges(); }
await pc.Engine.SyncAsync(me);
await phone.Engine.SyncAsync(mePhone);
await pc.Engine.SyncAsync(me);
decimal Price(Device d) { using var db = d.Open(); return db.Products.Find(riceId)!.SalePrice; }
Check(Price(pc) == 1600 && Price(phone) == 1600, $"newest price edit (phone, 1600) wins on both (PC {Price(pc)}, phone {Price(phone)})");

// ---- 5. Delete, shop-wide setting, "remember me" stays per device
using (var db = phone.Open()) { db.Users.Find(adminId)!.RememberTokenHash = "phone-token"; db.SaveChanges(); }
using (var db = pc.Open())
{
    db.Customers.Remove(db.Customers.Find(customerId)!);
    db.Settings.Find("ShopName")!.Value = "Al Fareed Cash & Carry";
    db.Settings.Add(new Setting { Key = "ReceiptFooter", Value = "Shukriya!" });
    db.Settings.Find("PrinterName")!.Value = "New PC printer";
    db.Users.Find(adminId)!.DisplayName = "Owner Sahib";
    db.SaveChanges();
}
await pc.Engine.SyncAsync(me);
await phone.Engine.SyncAsync(mePhone);
using (var db = phone.Open())
{
    Check(!db.Customers.Any() && db.Customers.IgnoreQueryFilters().Any(c => c.Id == customerId && c.IsDeleted), "customer deleted on the PC is deleted on the phone");
    var u = db.Users.Find(adminId)!;
    Check(u.DisplayName == "Owner Sahib", "user name change reached the phone");
    Check(u.RememberTokenHash == "phone-token", "phone kept its own 'remember me'");
}
Check(Setting(phone, "ShopName") == "Al Fareed Cash & Carry" && Setting(phone, "ReceiptFooter") == "Shukriya!", "business name and receipt footer reached the phone");
Check(Setting(phone, "PrinterName") == "Phone BT printer", "PC printer change did not reach the phone");

// ---- 6. Nothing is sent twice / applied twice
var again = await phone.Engine.SyncAsync(mePhone);
Check(again.Sent == 0 && again.Received == 0, "a second round with no changes sends and receives nothing");

// ---- 7. Daily copy: a second phone joins from a refreshed snapshot
drive.MakeShopSnapshotOld();
await pc.Engine.SyncAsync(me); // makes a new snapshot
var shop2 = await pc.Engine.FindShopAsync();
Check(shop2!.Info.PreviousSnapshotFileId.Length > 0 && shop2.Info.SnapshotFileId != shop!.Info.SnapshotFileId, "PC refreshed the full copy after a day");
var phone2 = NewDevice("phone2", "Android");
var prefix2 = await phone2.Engine.JoinAsync(shop2, new SyncDevice { Name = "Android 2", Platform = "Android" }, "A1");
Check(prefix2 == "A2", $"second phone got prefix A2 (got {prefix2})");
Check(Stock(phone2, riceId) == 27 && Cash(phone2) == 4500, "second phone has the same stock and cash");
using (var db = phone2.Open()) Check(db.Sales.Count() == 2 && db.Products.Find(riceId)!.SalePrice == 1600, "second phone has both bills and the newest price");
var shop3 = await pc.Engine.FindShopAsync();
Check(shop3!.Devices.Count == 3, $"Drive lists 3 devices (has {shop3.Devices.Count})");

// ---- 8. Turned off: nothing more is sent
phone2.Engine.TurnOff();
var off = await phone2.Engine.SyncAsync(new SyncDevice { Name = "Android 2", Platform = "Android", Prefix = "A2" });
Check(off.Sent == 0 && off.Received == 0, "a device with sync turned off does nothing");

Console.WriteLine();
Console.WriteLine(failures == 0 ? "All sync checks passed." : $"{failures} sync check(s) FAILED.");
try { Directory.Delete(dir, true); } catch { }
return failures == 0 ? 0 : 1;

record Device(string Name, string Id, string Platform, Func<ShopDbContext> Open, SyncEngine Engine);

/// <summary>Pretend Google Drive app folder in memory.</summary>
sealed class MemoryStore : IRemoteStore
{
    private readonly Dictionary<string, (string Name, DateTime Created, byte[] Data)> _files = new();
    private DateTime _clock = DateTime.UtcNow;

    private DateTime Tick() => _clock = (_clock < DateTime.UtcNow ? DateTime.UtcNow : _clock).AddMilliseconds(5);

    public Task<IReadOnlyList<RemoteFile>> ListAsync(DateTime? createdAfterUtc = null, string? exactName = null, CancellationToken ct = default)
    {
        IReadOnlyList<RemoteFile> list = _files
            .Where(f => createdAfterUtc == null || f.Value.Created > createdAfterUtc)
            .Where(f => exactName == null || f.Value.Name == exactName)
            .OrderBy(f => f.Value.Created)
            .Select(f => new RemoteFile(f.Key, f.Value.Name, f.Value.Created, f.Value.Data.Length)).ToList();
        return Task.FromResult(list);
    }

    public Task<RemoteFile> CreateAsync(string name, byte[] content, CancellationToken ct = default)
    {
        var id = Guid.NewGuid().ToString("N");
        var created = Tick();
        _files[id] = (name, created, content);
        return Task.FromResult(new RemoteFile(id, name, created, content.Length));
    }

    public Task UpdateAsync(string id, byte[] content, CancellationToken ct = default)
    {
        var f = _files[id];
        _files[id] = (f.Name, f.Created, content);
        return Task.CompletedTask;
    }

    public Task<byte[]> DownloadAsync(string id, CancellationToken ct = default) => Task.FromResult(_files[id].Data);

    public Task DeleteAsync(string id, CancellationToken ct = default)
    {
        _files.Remove(id);
        return Task.CompletedTask;
    }

    /// <summary>Pretends the last full copy was made two days ago.</summary>
    public void MakeShopSnapshotOld()
    {
        var (id, f) = _files.First(x => x.Value.Name == SyncFiles.ShopFile);
        var info = SyncFiles.FromJson<ShopInfo>(f.Data)!;
        info.SnapshotUtc = DateTime.UtcNow.AddDays(-2);
        _files[id] = (f.Name, f.Created, SyncFiles.ToJson(info));
    }
}
