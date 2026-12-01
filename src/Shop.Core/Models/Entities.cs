namespace Shop.Core.Models;

/// <summary>Fields every synced record carries (see docs/PROJECT.md, section 4).</summary>
public abstract class BaseEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime UpdatedAt { get; set; } = DateTime.UtcNow;
    public string DeviceId { get; set; } = string.Empty;
    public bool IsDeleted { get; set; }
}

public class Category : BaseEntity
{
    public string Name { get; set; } = string.Empty;
}

public class Product : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public Guid? CategoryId { get; set; }
    public Category? Category { get; set; }
    public decimal CostPrice { get; set; }
    public decimal SalePrice { get; set; }
    public decimal LowStockLevel { get; set; } = 5;
    public string Unit { get; set; } = "pcs";
}

public enum StockMovementType
{
    Opening = 0,
    Purchase = 1,
    Sale = 2,
    SaleReturn = 3,
    Adjustment = 4
}

/// <summary>
/// Stock is never stored as one number. Current stock = sum of Quantity for a product.
/// Positive adds stock, negative removes it.
/// </summary>
public class StockMovement : BaseEntity
{
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Quantity { get; set; }
    public StockMovementType Type { get; set; }
    public Guid? ReferenceId { get; set; }
    public string? Note { get; set; }
}

public class Customer : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
}

public class Supplier : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
}

public enum PaymentMethod
{
    Cash = 0,
    Udhaar = 1,
    Card = 2,
    BankTransfer = 3
}

public class Sale : BaseEntity
{
    /// <summary>Device-prefixed number, e.g. C1-0001 or A1-0001.</summary>
    public string InvoiceNo { get; set; } = string.Empty;
    public DateTime SaleDate { get; set; } = DateTime.UtcNow;
    public Guid? CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public PaymentMethod Payment { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public decimal PaidAmount { get; set; }
    public List<SaleItem> Items { get; set; } = new();
}

public class SaleItem : BaseEntity
{
    public Guid SaleId { get; set; }
    public Guid ProductId { get; set; }
    public Product? Product { get; set; }
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public decimal LineTotal => Quantity * UnitPrice;
}

/// <summary>Udhaar (credit) payments received from a customer.</summary>
public class CustomerPayment : BaseEntity
{
    public Guid CustomerId { get; set; }
    public Customer? Customer { get; set; }
    public decimal Amount { get; set; }
    public DateTime PaidOn { get; set; } = DateTime.UtcNow;
    public string? Note { get; set; }
}

public class Expense : BaseEntity
{
    public string Title { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime SpentOn { get; set; } = DateTime.UtcNow;
}

/// <summary>Every save also writes one row here; the sync service uploads pending rows to Google Drive.</summary>
public class SyncOutboxEntry
{
    public long Id { get; set; }
    public string EntityType { get; set; } = string.Empty;
    public Guid EntityId { get; set; }
    public string Operation { get; set; } = "Upsert";
    public string PayloadJson { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public bool IsUploaded { get; set; }
}

/// <summary>Change files from other devices that have already been applied.</summary>
public class SyncProcessedFile
{
    public string FileId { get; set; } = string.Empty;
    public DateTime ProcessedAt { get; set; } = DateTime.UtcNow;
}
