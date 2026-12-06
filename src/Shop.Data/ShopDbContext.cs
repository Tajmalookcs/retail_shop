using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using Shop.Core.Models;

namespace Shop.Data;

public class ShopDbContext : DbContext
{
    private readonly string _deviceId;

    public ShopDbContext(DbContextOptions<ShopDbContext> options, string deviceId = "") : base(options)
    {
        _deviceId = deviceId;
    }

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Product> Products => Set<Product>();
    public DbSet<StockMovement> StockMovements => Set<StockMovement>();
    public DbSet<Customer> Customers => Set<Customer>();
    public DbSet<CustomerPayment> CustomerPayments => Set<CustomerPayment>();
    public DbSet<Supplier> Suppliers => Set<Supplier>();
    public DbSet<SupplierPayment> SupplierPayments => Set<SupplierPayment>();
    public DbSet<Purchase> Purchases => Set<Purchase>();
    public DbSet<Employee> Employees => Set<Employee>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<SaleReturn> SaleReturns => Set<SaleReturn>();
    public DbSet<Account> Accounts => Set<Account>();
    public DbSet<MoneyEntry> MoneyEntries => Set<MoneyEntry>();
    public DbSet<Expense> Expenses => Set<Expense>();
    public DbSet<CashClosing> CashClosings => Set<CashClosing>();
    public DbSet<Setting> Settings => Set<Setting>();
    public DbSet<SyncOutboxEntry> SyncOutbox => Set<SyncOutboxEntry>();
    public DbSet<SyncProcessedFile> SyncProcessedFiles => Set<SyncProcessedFile>();

    /// <summary>Creates a context for a local SQLite file (used on both PC and Android).</summary>
    public static ShopDbContext CreateSqlite(string dbPath, string deviceId)
    {
        var options = new DbContextOptionsBuilder<ShopDbContext>()
            .UseSqlite($"Data Source={dbPath}")
            .Options;
        return new ShopDbContext(options, deviceId);
    }

    protected override void ConfigureConventions(ModelConfigurationBuilder builder)
    {
        // SQLite has no decimal type; store as REAL so totals can be summed in the database.
        builder.Properties<decimal>().HaveConversion<double>();
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Soft-deleted rows are hidden from normal queries.
        b.Entity<Category>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<Product>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<Customer>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<Supplier>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<Employee>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<Account>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<Expense>().HasQueryFilter(e => !e.IsDeleted);

        b.Entity<User>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<User>().HasIndex(u => u.Username);
        b.Entity<Product>().HasIndex(p => p.Barcode);
        b.Entity<Product>().HasIndex(p => p.Name);
        b.Entity<Sale>().HasIndex(s => s.InvoiceNo).IsUnique();
        b.Entity<Sale>().HasIndex(s => s.SaleDate);
        b.Entity<StockMovement>().HasIndex(m => m.ProductId);
        b.Entity<MoneyEntry>().HasIndex(m => m.AccountId);
        b.Entity<SyncOutboxEntry>().HasIndex(o => o.IsUploaded);
        b.Entity<SyncProcessedFile>().HasKey(f => f.FileId);
        b.Entity<Setting>().HasKey(s => s.Key);

        b.Entity<Sale>().HasMany(s => s.Items).WithOne().HasForeignKey(i => i.SaleId);
        b.Entity<Sale>().Ignore(s => s.Profit);
        b.Entity<Expense>().Ignore(e => e.Title);
        b.Entity<CashClosing>().Ignore(c => c.Difference);
    }

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        ReferenceHandler = ReferenceHandler.IgnoreCycles
    };

    /// <summary>
    /// True while the sync engine writes records that came from another device: they keep their own
    /// time stamps and are not sent back out (no outbox rows).
    /// </summary>
    public bool ApplyingRemote { get; set; }

    /// <summary>Stamps sync fields and writes an outbox row for every changed record.</summary>
    private void BeforeSave()
    {
        if (ApplyingRemote) return;
        var now = DateTime.UtcNow;

        // Settings: stamp the time; shop-wide ones (business details, FBR...) also go to the outbox.
        foreach (var entry in ChangeTracker.Entries<Setting>()
                     .Where(e => e.State is EntityState.Added or EntityState.Modified).ToList())
        {
            entry.Entity.UpdatedAt = now;
            if (!Sync.SyncRules.IsShared(entry.Entity.Key)) continue;
            SyncOutbox.Add(new SyncOutboxEntry
            {
                EntityType = nameof(Setting),
                EntityId = Guid.Empty,
                Operation = "Upsert",
                PayloadJson = JsonSerializer.Serialize(entry.Entity, JsonOptions),
                CreatedAt = now
            });
        }

        var changed = ChangeTracker.Entries<BaseEntity>()
            .Where(e => e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted)
            .ToList();

        foreach (var entry in changed)
        {
            if (entry.State == EntityState.Deleted)
            {
                // Never hard-delete synced data; mark it instead.
                entry.State = EntityState.Modified;
                entry.Entity.IsDeleted = true;
            }

            entry.Entity.UpdatedAt = now;
            if (entry.State == EntityState.Added && string.IsNullOrEmpty(entry.Entity.DeviceId))
                entry.Entity.DeviceId = _deviceId;

            SyncOutbox.Add(new SyncOutboxEntry
            {
                EntityType = entry.Entity.GetType().Name,
                EntityId = entry.Entity.Id,
                Operation = entry.Entity.IsDeleted ? "Delete" : "Upsert",
                PayloadJson = JsonSerializer.Serialize(entry.Entity, entry.Entity.GetType(), JsonOptions),
                CreatedAt = now
            });
        }
    }

    public override int SaveChanges()
    {
        BeforeSave();
        return base.SaveChanges();
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        BeforeSave();
        return base.SaveChangesAsync(cancellationToken);
    }
}
