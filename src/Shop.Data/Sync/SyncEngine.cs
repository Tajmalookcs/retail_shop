using System.Reflection;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Shop.Core.Models;

namespace Shop.Data.Sync;

/// <summary>What one sync round did.</summary>
public sealed record SyncResult(int Sent, int Received, DateTime FinishedUtc);

/// <summary>The shop found in the signed-in Google account's hidden Drive folder.</summary>
public sealed record ShopOnDrive(ShopInfo Info, string InfoFileId, List<SyncDevice> Devices, string? DevicesFileId);

/// <summary>
/// Keeps a shop's devices in step through a shared folder (Google Drive's hidden app folder).
/// See docs/PROJECT.md section 5:
/// - every save writes outbox rows; <see cref="SyncAsync"/> uploads them as one small change file,
///   downloads the other devices' change files and applies them (the newest change of a record wins);
/// - the first device uploads a full copy (snapshot) so joining devices download one file;
/// - snapshots are refreshed daily and change files older than 30 days are removed.
/// No MAUI code here, so the automatic test (tests/SyncCheck) can run it on two pretend devices.
/// </summary>
public sealed class SyncEngine
{
    private readonly Func<ShopDbContext> _open;
    private readonly IRemoteStore _store;
    private readonly string _deviceId;

    public static readonly TimeSpan SnapshotEvery = TimeSpan.FromHours(24);
    public static readonly TimeSpan KeepChangeFiles = TimeSpan.FromDays(30);
    /// <summary>Drive's file list can be a little behind; look back this far and skip files already applied.</summary>
    private static readonly TimeSpan ListMargin = TimeSpan.FromMinutes(10);

    public SyncEngine(Func<ShopDbContext> open, IRemoteStore store, string deviceId)
    {
        _open = open;
        _store = store;
        _deviceId = deviceId;
    }

    // ------------------------------------------------------------------ local state

    public static string LocalGet(ShopDbContext db, string key) => db.Settings.AsNoTracking().FirstOrDefault(s => s.Key == key)?.Value ?? "";

    public static void LocalSet(ShopDbContext db, string key, string value)
    {
        var row = db.Settings.Find(key);
        if (row == null) db.Settings.Add(new Setting { Key = key, Value = value });
        else row.Value = value;
    }

    private void SetLocal(params (string Key, string Value)[] values)
    {
        using var db = _open();
        foreach (var (k, v) in values) LocalSet(db, k, v);
        db.SaveChanges();
    }

    private string GetLocal(string key)
    {
        using var db = _open();
        return LocalGet(db, key);
    }

    private static DateTime? ParseUtc(string s) =>
        DateTime.TryParse(s, null, System.Globalization.DateTimeStyles.RoundtripKind, out var d) ? d : null;

    private static string Iso(DateTime utc) => utc.ToString("O");

    public bool IsEnabled => GetLocal(SyncRules.KeyEnabled) == "1";

    /// <summary>Changes on this device not yet sent.</summary>
    public int PendingCount()
    {
        using var db = _open();
        return db.SyncOutbox.Count(o => !o.IsUploaded);
    }

    /// <summary>True when this device has its own shop data (users, products, sales…), not just the empty start.</summary>
    public bool LocalHasData()
    {
        using var db = _open();
        return db.Users.IgnoreQueryFilters().Any() || db.Products.IgnoreQueryFilters().Any()
               || db.Sales.Any() || db.Customers.IgnoreQueryFilters().Any() || db.Purchases.Any();
    }

    // ------------------------------------------------------------------ shop on Drive

    /// <summary>The shop in this Google account's app folder, or null if there is none yet.</summary>
    public async Task<ShopOnDrive?> FindShopAsync(CancellationToken ct = default)
    {
        var shopFile = (await _store.ListAsync(exactName: SyncFiles.ShopFile, ct: ct))
            .OrderByDescending(f => f.CreatedUtc).FirstOrDefault();
        if (shopFile == null) return null;
        var info = SyncFiles.FromJson<ShopInfo>(await _store.DownloadAsync(shopFile.Id, ct));
        if (info == null || info.ShopId.Length == 0) return null;

        var devFile = (await _store.ListAsync(exactName: SyncFiles.DevicesFile, ct: ct))
            .OrderByDescending(f => f.CreatedUtc).FirstOrDefault();
        var devices = devFile == null ? new List<SyncDevice>()
            : SyncFiles.FromJson<List<SyncDevice>>(await _store.DownloadAsync(devFile.Id, ct)) ?? new();
        return new ShopOnDrive(info, shopFile.Id, devices, devFile?.Id);
    }

    /// <summary>
    /// This device starts the shop on Drive: uploads a full copy of its data and registers itself.
    /// Used by the first device (or when the Drive folder is empty).
    /// </summary>
    public async Task<ShopOnDrive> CreateShopAsync(string shopName, SyncDevice me, CancellationToken ct = default)
    {
        var shopId = Guid.NewGuid().ToString("N");
        var snapshot = await UploadSnapshotAsync(shopId, ct);

        var info = new ShopInfo
        {
            ShopId = shopId,
            ShopName = shopName,
            CreatedUtc = snapshot.CreatedUtc,
            CreatedByDevice = _deviceId,
            SnapshotFileId = snapshot.Id,
            SnapshotUtc = snapshot.CreatedUtc
        };
        var infoFile = await _store.CreateAsync(SyncFiles.ShopFile, SyncFiles.ToJson(info), ct);

        me.DeviceId = _deviceId;
        me.LastSeenUtc = DateTime.UtcNow;
        var devices = new List<SyncDevice> { me };
        var devFile = await _store.CreateAsync(SyncFiles.DevicesFile, SyncFiles.ToJson(devices), ct);

        // Everything is in the snapshot: nothing left to send.
        using (var db = _open())
        {
            db.SyncOutbox.ExecuteDelete();
            db.SyncProcessedFiles.ExecuteDelete();
            LocalSet(db, SyncRules.KeyEnabled, "1");
            LocalSet(db, SyncRules.KeyShopId, shopId);
            LocalSet(db, SyncRules.KeyLastPull, Iso(snapshot.CreatedUtc));
            LocalSet(db, SyncRules.KeyLastDeviceUpdate, Iso(DateTime.UtcNow));
            LocalSet(db, SyncRules.KeyLastCleanup, Iso(DateTime.UtcNow));
            db.SaveChanges();
        }
        return new ShopOnDrive(info, infoFile.Id, devices, devFile.Id);
    }

    /// <summary>
    /// This device joins the shop: its own data is removed (the app backs it up first), the shop's
    /// full copy and later changes are downloaded, and it gets a free invoice prefix.
    /// Returns the prefix (e.g. "A1").
    /// </summary>
    public async Task<string> JoinAsync(ShopOnDrive shop, SyncDevice me, string currentPrefix, CancellationToken ct = default)
    {
        if (shop.Info.SnapshotFileId.Length == 0) throw new SyncRemoteException("The shop on Google Drive has no data copy yet. Open the app on the shop's first device and try again.");
        var snapshot = SyncFiles.Unpack(await _store.DownloadAsync(shop.Info.SnapshotFileId, ct));

        // Download every change made after the copy before touching local data.
        var since = shop.Info.SnapshotUtc - ListMargin;
        var later = (await _store.ListAsync(since, ct: ct))
            .Where(f => SyncFiles.IsChangeFile(f.Name) && !SyncFiles.IsFromDevice(f.Name, _deviceId))
            .OrderBy(f => f.CreatedUtc).ToList();
        var laterSets = new List<(RemoteFile File, ChangeSet Set)>();
        foreach (var f in later) laterSets.Add((f, SyncFiles.Unpack(await _store.DownloadAsync(f.Id, ct))));

        WipeLocal();
        Apply(snapshot.Changes);
        Apply(laterSets.SelectMany(x => x.Set.Changes));

        // Invoice prefix: keep this device's own if no other device uses it.
        var prefix = AssignPrefix(shop.Devices, me.Platform, currentPrefix);
        me.DeviceId = _deviceId;
        me.Prefix = prefix;

        using (var db = _open())
        {
            foreach (var (file, _) in laterSets)
                db.SyncProcessedFiles.Add(new SyncProcessedFile { FileId = file.Id, ProcessedAt = DateTime.UtcNow });
            LocalSet(db, "CounterCode", prefix);
            LocalSet(db, "NextInvoice", (MaxNumber(db.Sales.Select(s => s.InvoiceNo).ToList(), prefix + "-") + 1).ToString());
            LocalSet(db, "NextPurchase", (MaxNumber(db.Purchases.Select(p => p.PurchaseNo).ToList(), $"P-{prefix}-") + 1).ToString());
            LocalSet(db, SyncRules.KeyEnabled, "1");
            LocalSet(db, SyncRules.KeyShopId, shop.Info.ShopId);
            var newest = later.Count > 0 ? later.Max(f => f.CreatedUtc) : shop.Info.SnapshotUtc;
            LocalSet(db, SyncRules.KeyLastPull, Iso(newest));
            LocalSet(db, SyncRules.KeyLastCleanup, Iso(DateTime.UtcNow));
            db.SaveChanges();
        }

        await SaveDeviceAsync(shop, me, ct);
        return prefix;
    }

    /// <summary>Stops syncing on this device (its data stays).</summary>
    public void TurnOff() => SetLocal((SyncRules.KeyEnabled, "0"));

    // ------------------------------------------------------------------ one sync round

    /// <summary>Sends this device's changes, applies the other devices' changes, and tidies the folder daily.</summary>
    public async Task<SyncResult> SyncAsync(SyncDevice me, CancellationToken ct = default)
    {
        if (!IsEnabled) return new SyncResult(0, 0, DateTime.UtcNow);
        var shop = await FindShopAsync(ct);
        var myShop = GetLocal(SyncRules.KeyShopId);
        if (shop == null || shop.Info.ShopId != myShop)
            throw new SyncShopChangedException("The shop data on Google Drive was removed or replaced. Open Backup & Sync to set up sync again.");

        var sent = await PushAsync(shop.Info.ShopId, ct);
        var received = await PullAsync(ct);

        var now = DateTime.UtcNow;
        if (now - shop.Info.SnapshotUtc > SnapshotEvery)
            shop = await RefreshSnapshotAsync(shop, ct);

        var lastCleanup = ParseUtc(GetLocal(SyncRules.KeyLastCleanup)) ?? DateTime.MinValue;
        if (now - lastCleanup > TimeSpan.FromHours(24))
        {
            await CleanupAsync(shop, ct);
            SetLocal((SyncRules.KeyLastCleanup, Iso(now)));
        }

        var lastDevice = ParseUtc(GetLocal(SyncRules.KeyLastDeviceUpdate)) ?? DateTime.MinValue;
        var listed = shop.Devices.FirstOrDefault(d => d.DeviceId == _deviceId);
        if (now - lastDevice > TimeSpan.FromMinutes(10) || listed == null || listed.Name != me.Name || listed.Prefix != me.Prefix)
            await SaveDeviceAsync(shop, me, ct);

        return new SyncResult(sent, received, DateTime.UtcNow);
    }

    /// <summary>Uploads pending outbox rows as one change file. Returns how many records were sent.</summary>
    public async Task<int> PushAsync(string shopId, CancellationToken ct = default)
    {
        List<SyncOutboxEntry> pending;
        using (var db = _open())
            pending = db.SyncOutbox.AsNoTracking().Where(o => !o.IsUploaded).OrderBy(o => o.Id).Take(5000).ToList();
        if (pending.Count == 0) return 0;

        var set = new ChangeSet { Device = _deviceId, ShopId = shopId, Created = DateTime.UtcNow };
        foreach (var o in pending)
        {
            JsonElement payload;
            try { payload = JsonDocument.Parse(o.PayloadJson).RootElement.Clone(); }
            catch (JsonException) { continue; }
            var id = o.EntityType == nameof(Setting)
                ? (payload.TryGetProperty("Key", out var k) ? k.GetString() ?? "" : "")
                : o.EntityId.ToString();
            set.Changes.Add(new Change { T = o.EntityType, Id = id, Op = o.Operation, P = payload });
        }

        var lastId = pending[^1].Id;
        await _store.CreateAsync(SyncFiles.ChangeFileName(_deviceId, set.Created, lastId), SyncFiles.Pack(set), ct);

        using (var db = _open())
        {
            db.SyncOutbox.Where(o => o.Id <= lastId).ExecuteUpdate(s => s.SetProperty(o => o.IsUploaded, true));
            // Sent rows are not needed any more; keep a few days for troubleshooting.
            var old = DateTime.UtcNow.AddDays(-3);
            db.SyncOutbox.Where(o => o.IsUploaded && o.CreatedAt < old).ExecuteDelete();
        }
        return set.Changes.Count;
    }

    /// <summary>Downloads and applies change files from the other devices. Returns how many records changed here.</summary>
    public async Task<int> PullAsync(CancellationToken ct = default)
    {
        var lastPull = ParseUtc(GetLocal(SyncRules.KeyLastPull));
        var files = (await _store.ListAsync(lastPull?.Subtract(ListMargin), ct: ct))
            .Where(f => SyncFiles.IsChangeFile(f.Name) && !SyncFiles.IsFromDevice(f.Name, _deviceId))
            .OrderBy(f => f.CreatedUtc).ToList();
        if (files.Count == 0) return 0;

        HashSet<string> done;
        using (var db = _open())
        {
            var ids = files.Select(f => f.Id).ToList();
            done = db.SyncProcessedFiles.Where(p => ids.Contains(p.FileId)).Select(p => p.FileId).ToHashSet();
        }
        var fresh = files.Where(f => !done.Contains(f.Id)).ToList();

        var changes = new List<Change>();
        foreach (var f in fresh) changes.AddRange(SyncFiles.Unpack(await _store.DownloadAsync(f.Id, ct)).Changes);
        var applied = changes.Count > 0 ? Apply(changes) : 0;

        using (var db = _open())
        {
            foreach (var f in fresh) db.SyncProcessedFiles.Add(new SyncProcessedFile { FileId = f.Id, ProcessedAt = DateTime.UtcNow });
            LocalSet(db, SyncRules.KeyLastPull, Iso(files.Max(f => f.CreatedUtc)));
            db.SaveChanges();
            var old = DateTime.UtcNow - KeepChangeFiles - TimeSpan.FromDays(10);
            db.SyncProcessedFiles.Where(p => p.ProcessedAt < old).ExecuteDelete();
        }
        return applied;
    }

    // ------------------------------------------------------------------ snapshots and tidying

    private async Task<RemoteFile> UploadSnapshotAsync(string shopId, CancellationToken ct)
    {
        var set = BuildSnapshot(shopId);
        return await _store.CreateAsync(SyncFiles.SnapshotFileName(_deviceId, set.Created), SyncFiles.Pack(set), ct);
    }

    /// <summary>Every record of the shop (deleted ones too, so deletions reach joining devices) and the shop-wide settings.</summary>
    public ChangeSet BuildSnapshot(string shopId)
    {
        var set = new ChangeSet { Device = _deviceId, ShopId = shopId, Created = DateTime.UtcNow };
        using var db = _open();
        foreach (var type in SyncRules.EntityOrder)
            Generic(nameof(SnapshotType), type).Invoke(null, new object[] { db, set.Changes });
        foreach (var s in db.Settings.AsNoTracking().ToList().Where(s => SyncRules.IsShared(s.Key)))
            set.Changes.Add(new Change { T = nameof(Setting), Id = s.Key, P = JsonSerializer.SerializeToElement(s, SyncFiles.Json) });
        return set;
    }

    private static void SnapshotType<T>(ShopDbContext db, List<Change> into) where T : BaseEntity
    {
        foreach (var e in db.Set<T>().IgnoreQueryFilters().AsNoTracking().ToList())
            into.Add(new Change
            {
                T = typeof(T).Name,
                Id = e.Id.ToString(),
                Op = e.IsDeleted ? "Delete" : "Upsert",
                P = JsonSerializer.SerializeToElement(e, SyncFiles.Json)
            });
    }

    /// <summary>Makes a new full copy (after this device is up to date) and points shop.json at it.</summary>
    private async Task<ShopOnDrive> RefreshSnapshotAsync(ShopOnDrive shop, CancellationToken ct)
    {
        var snapshot = await UploadSnapshotAsync(shop.Info.ShopId, ct);
        var oldSpare = shop.Info.PreviousSnapshotFileId;
        shop.Info.PreviousSnapshotFileId = shop.Info.SnapshotFileId;
        shop.Info.SnapshotFileId = snapshot.Id;
        shop.Info.SnapshotUtc = snapshot.CreatedUtc;
        await _store.UpdateAsync(shop.InfoFileId, SyncFiles.ToJson(shop.Info), ct);
        if (oldSpare.Length > 0) await _store.DeleteAsync(oldSpare, ct);
        return shop;
    }

    /// <summary>Deletes change files older than 30 days that are already inside the spare snapshot, and stray snapshots.</summary>
    private async Task CleanupAsync(ShopOnDrive shop, CancellationToken ct)
    {
        var all = await _store.ListAsync(ct: ct);
        var keepSnapshots = new HashSet<string> { shop.Info.SnapshotFileId, shop.Info.PreviousSnapshotFileId };
        var cutoff = DateTime.UtcNow - KeepChangeFiles;
        var older = shop.Info.PreviousSnapshotFileId.Length > 0
            ? all.FirstOrDefault(f => f.Id == shop.Info.PreviousSnapshotFileId)?.CreatedUtc ?? shop.Info.SnapshotUtc
            : shop.Info.SnapshotUtc;
        foreach (var f in all)
        {
            bool oldChange = SyncFiles.IsChangeFile(f.Name) && f.CreatedUtc < cutoff && f.CreatedUtc < older;
            bool straySnapshot = f.Name.StartsWith(SyncFiles.SnapshotPrefix, StringComparison.Ordinal)
                                 && !keepSnapshots.Contains(f.Id) && f.CreatedUtc < DateTime.UtcNow.AddHours(-1);
            if (oldChange || straySnapshot) await _store.DeleteAsync(f.Id, ct);
        }
    }

    /// <summary>Adds or updates this device in devices.json.</summary>
    private async Task SaveDeviceAsync(ShopOnDrive shop, SyncDevice me, CancellationToken ct)
    {
        // Read again just before writing so another device's update is not lost.
        var devFile = (await _store.ListAsync(exactName: SyncFiles.DevicesFile, ct: ct)).OrderByDescending(f => f.CreatedUtc).FirstOrDefault();
        var devices = devFile == null ? new List<SyncDevice>()
            : SyncFiles.FromJson<List<SyncDevice>>(await _store.DownloadAsync(devFile.Id, ct)) ?? new();
        devices.RemoveAll(d => d.DeviceId == _deviceId);
        me.DeviceId = _deviceId;
        me.LastSeenUtc = DateTime.UtcNow;
        devices.Add(me);
        if (devFile == null) await _store.CreateAsync(SyncFiles.DevicesFile, SyncFiles.ToJson(devices), ct);
        else await _store.UpdateAsync(devFile.Id, SyncFiles.ToJson(devices), ct);
        shop.Devices.Clear();
        shop.Devices.AddRange(devices);
        SetLocal((SyncRules.KeyLastDeviceUpdate, Iso(DateTime.UtcNow)));
    }

    /// <summary>Keeps the device's own prefix if free; otherwise the first free one (C1, C2… on PCs, A1, A2… on phones).</summary>
    public string AssignPrefix(IEnumerable<SyncDevice> devices, string platform, string current)
    {
        var used = devices.Where(d => d.DeviceId != _deviceId).Select(d => d.Prefix).ToHashSet(StringComparer.OrdinalIgnoreCase);
        using (var db = _open())
        {
            foreach (var no in db.Sales.Where(s => s.DeviceId != _deviceId).Select(s => s.InvoiceNo).ToList())
            {
                var dash = no.IndexOf('-');
                if (dash > 0) used.Add(no[..dash]);
            }
        }
        var letter = platform.Equals("Android", StringComparison.OrdinalIgnoreCase) ? "A" : "C";
        if (current.Length > 0 && !used.Contains(current)) return current;
        for (var n = 1; ; n++)
            if (!used.Contains(letter + n)) return letter + n;
    }

    private static int MaxNumber(IEnumerable<string> numbers, string prefix)
    {
        var max = 0;
        foreach (var no in numbers)
            if (no.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) && int.TryParse(no[prefix.Length..], out var n) && n > max)
                max = n;
        return max;
    }

    // ------------------------------------------------------------------ applying changes

    /// <summary>
    /// Writes records from other devices. For each record only its newest version counts, and it replaces
    /// the local one only if it is newer. Returns how many records were added or changed.
    /// </summary>
    public int Apply(IEnumerable<Change> changes)
    {
        var latest = changes
            .Where(c => c.Id.Length > 0)
            .GroupBy(c => (c.T, c.Id))
            .Select(g => g.OrderByDescending(c => c.UpdatedAt()).First())
            .ToList();
        if (latest.Count == 0) return 0;

        using var db = _open();
        db.ApplyingRemote = true;
        db.Database.OpenConnection();
        try
        {
            // Records may arrive before the ones they point to (e.g. a sale line before its product's file).
            db.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF;");
            var count = 0;
            foreach (var type in SyncRules.EntityOrder)
            {
                var items = latest.Where(c => c.T == type.Name).ToList();
                if (items.Count > 0) count += (int)Generic(nameof(ApplyType), type).Invoke(null, new object[] { db, items })!;
            }
            count += ApplySettings(db, latest.Where(c => c.T == nameof(Setting)).ToList());
            db.SaveChanges();
            return count;
        }
        finally
        {
            db.Database.ExecuteSqlRaw("PRAGMA foreign_keys = ON;");
            db.Database.CloseConnection();
        }
    }

    private static int ApplyType<T>(ShopDbContext db, List<Change> items) where T : BaseEntity
    {
        var ids = items.Select(i => Guid.TryParse(i.Id, out var g) ? g : Guid.Empty).Where(g => g != Guid.Empty).ToList();
        var existing = new Dictionary<Guid, T>();
        foreach (var chunk in ids.Chunk(500))
        {
            var part = chunk.ToList();
            foreach (var e in db.Set<T>().IgnoreQueryFilters().Where(e => part.Contains(e.Id)).ToList())
                existing[e.Id] = e;
        }
        var navigations = db.Model.FindEntityType(typeof(T))!.GetNavigations()
            .Select(n => n.PropertyInfo).Where(p => p != null).ToList();

        var count = 0;
        foreach (var item in items)
        {
            T? remote;
            try { remote = item.P.Deserialize<T>(SyncFiles.Json); }
            catch (JsonException) { continue; }
            if (remote == null || remote.Id == Guid.Empty) continue;
            foreach (var nav in navigations) nav!.SetValue(remote, null); // e.g. Sale.Items arrive as their own records

            if (!existing.TryGetValue(remote.Id, out var local))
            {
                if (remote is User newUser) newUser.RememberTokenHash = ""; // "remember me" belongs to one device
                db.Set<T>().Add(remote);
                existing[remote.Id] = remote;
                count++;
            }
            else if (remote.UpdatedAt > local.UpdatedAt)
            {
                var keepToken = (local as User)?.RememberTokenHash;
                db.Entry(local).CurrentValues.SetValues(remote);
                if (local is User u) u.RememberTokenHash = keepToken ?? "";
                count++;
            }
        }
        return count;
    }

    private static int ApplySettings(ShopDbContext db, List<Change> items)
    {
        var count = 0;
        foreach (var item in items)
        {
            Setting? remote;
            try { remote = item.P.Deserialize<Setting>(SyncFiles.Json); }
            catch (JsonException) { continue; }
            if (remote == null || !SyncRules.IsShared(remote.Key)) continue;
            var local = db.Settings.Find(remote.Key);
            if (local == null)
            {
                db.Settings.Add(new Setting { Key = remote.Key, Value = remote.Value, UpdatedAt = remote.UpdatedAt });
                count++;
            }
            else if (remote.UpdatedAt > local.UpdatedAt)
            {
                local.Value = remote.Value;
                local.UpdatedAt = remote.UpdatedAt;
                count++;
            }
        }
        return count;
    }

    /// <summary>Removes this device's shop data before joining (licence, trial, printer and other device settings stay).</summary>
    public void WipeLocal()
    {
        using var db = _open();
        db.Database.OpenConnection();
        try
        {
            db.Database.ExecuteSqlRaw("PRAGMA foreign_keys = OFF;");
            foreach (var type in SyncRules.EntityOrder.Reverse())
                Generic(nameof(WipeType), type).Invoke(null, new object[] { db });
            db.SyncOutbox.ExecuteDelete();
            db.SyncProcessedFiles.ExecuteDelete();
            var keys = db.Settings.Select(s => s.Key).ToList()
                .Where(k => SyncRules.IsShared(k) || k.StartsWith("Next", StringComparison.Ordinal) || k.StartsWith("Sync.", StringComparison.Ordinal))
                .ToList();
            db.Settings.Where(s => keys.Contains(s.Key)).ExecuteDelete();
        }
        finally
        {
            db.Database.ExecuteSqlRaw("PRAGMA foreign_keys = ON;");
            db.Database.CloseConnection();
        }
    }

    private static void WipeType<T>(ShopDbContext db) where T : BaseEntity => db.Set<T>().IgnoreQueryFilters().ExecuteDelete();

    private static MethodInfo Generic(string name, Type type) =>
        typeof(SyncEngine).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Static)!.MakeGenericMethod(type);
}
