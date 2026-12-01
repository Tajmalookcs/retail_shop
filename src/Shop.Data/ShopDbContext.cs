using System.Text.Json;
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
    public DbSet<Sale> Sales => Set<Sale>();
    public DbSet<SaleItem> SaleItems => Set<SaleItem>();
    public DbSet<Expense> Expenses => Set<Expense>();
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

    protected override void OnModelCreating(ModelBuilder b)
    {
        // Soft-deleted rows are hidden from normal queries.
        b.Entity<Category>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<Product>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<Customer>().HasQueryFilter(e => !e.IsDeleted);
        b.Entity<Expense>().HasQueryFilter(e => !e.IsDeleted);

        b.Entity<Product>().HasIndex(p => p.Barcode);
        b.Entity<Sale>().HasIndex(s => s.InvoiceNo).IsUnique();
        b.Entity<StockMovement>().HasIndex(m => m.ProductId);
        b.Entity<SyncOutboxEntry>().HasIndex(o => o.IsUploaded);
        b.Entity<SyncProcessedFile>().HasKey(f => f.FileId);

        b.Entity<Sale>().HasMany(s => s.Items).WithOne().HasForeignKey(i => i.SaleId);
    }

    /// <summary>Stamps sync fields and writes an outbox row for every changed record.</summary>
    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        var now = DateTime.UtcNow;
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
                PayloadJson = JsonSerializer.Serialize(entry.Entity, entry.Entity.GetType()),
                CreatedAt = now
            });
        }

        return await base.SaveChangesAsync(cancellationToken);
    }
}
