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

// ---------------------------------------------------------------- Products & stock

public class Category : BaseEntity
{
    public string Name { get; set; } = string.Empty;
}

public static class SaleTypes
{
    public const string Standard = "Goods at Standard Rate (default)";
    public const string ThirdSchedule = "3rd Schedule Goods";
    public const string Reduced = "Goods at Reduced Rate";
    public static readonly string[] All = { Standard, ThirdSchedule, Reduced };

    public static string Short(string saleType) => saleType switch
    {
        ThirdSchedule => "3rd Schedule",
        Reduced => "Reduced rate",
        _ => "Standard"
    };
}

public class Product : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Barcode { get; set; }
    public string Category { get; set; } = string.Empty;
    public string Unit { get; set; } = "pcs";
    public decimal CostPrice { get; set; }
    /// <summary>Selling price, sales tax included.</summary>
    public decimal SalePrice { get; set; }
    public decimal LowStockLevel { get; set; } = 5;
    public bool IsActive { get; set; } = true;

    // FBR
    public string HsCode { get; set; } = string.Empty;
    public string FbrUnit { get; set; } = "Numbers, pieces, units";
    public string SaleType { get; set; } = SaleTypes.Standard;
    public decimal TaxRate { get; set; } = 18;
    /// <summary>Printed retail price, for 3rd Schedule goods.</summary>
    public decimal RetailPrice { get; set; }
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
    public decimal Quantity { get; set; }
    public StockMovementType Type { get; set; }
    public Guid? ReferenceId { get; set; }
    public string? Note { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
}

// ---------------------------------------------------------------- People

public class Customer : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
    public decimal OpeningBalance { get; set; }

    // FBR buyer details
    public string BuyerType { get; set; } = "Unregistered";
    public string? NtnCnic { get; set; }
    public string Province { get; set; } = "Punjab";
}

public class Supplier : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string? Phone { get; set; }
    public string? Address { get; set; }
    /// <summary>What we owed the supplier when added.</summary>
    public decimal OpeningBalance { get; set; }
}

public static class Roles
{
    public const string Admin = "Admin";
    public const string Cashier = "Cashier";
    public static readonly string[] All = { Admin, Cashier };
}

/// <summary>A person who can log in. Passwords are stored only as a salted hash.</summary>
public class User : BaseEntity
{
    /// <summary>Login name, stored in lower case.</summary>
    public string Username { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public string Role { get; set; } = Roles.Cashier;
    public string PasswordHash { get; set; } = string.Empty;
    public string PasswordSalt { get; set; } = string.Empty;
    public bool IsActive { get; set; } = true;
    /// <summary>Hash of the "remember me" token kept on this device (empty = not remembered).</summary>
    public string RememberTokenHash { get; set; } = string.Empty;
    public DateTime? LastLogin { get; set; }
}

public class Employee : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Role { get; set; } = "Cashier";
    public string? Phone { get; set; }
}

// ---------------------------------------------------------------- Money

public static class AccountKinds
{
    public const string Cash = "Cash";
    public const string Petty = "Petty";
    public const string Bank = "Bank";
    public const string Wallet = "Wallet";
}

/// <summary>
/// Any place money is kept: cash in hand, petty cash, a bank account or a mobile wallet.
/// Balance = OpeningBalance + sum of its MoneyEntry rows.
/// </summary>
public class Account : BaseEntity
{
    public string Name { get; set; } = string.Empty;
    public string Kind { get; set; } = AccountKinds.Bank;
    public string? Number { get; set; }
    public decimal OpeningBalance { get; set; }
}

/// <summary>Every movement of money in or out of an account (positive = in).</summary>
public class MoneyEntry : BaseEntity
{
    public Guid AccountId { get; set; }
    public decimal Amount { get; set; }
    public string Title { get; set; } = string.Empty;
    /// <summary>Sale, Payment, SupplierPayment, Purchase, Expense, Transfer, Refund, Other.</summary>
    public string Source { get; set; } = "Other";
    public Guid? ReferenceId { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
}

public class Expense : BaseEntity
{
    public string Type { get; set; } = "Other";
    public string? Note { get; set; }
    public decimal Amount { get; set; }
    public Guid AccountId { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
    public string Title => string.IsNullOrWhiteSpace(Note) ? Type : $"{Type} – {Note}";
}

/// <summary>Day-end cash count.</summary>
public class CashClosing : BaseEntity
{
    public DateTime Date { get; set; } = DateTime.Today;
    public decimal Expected { get; set; }
    public decimal Counted { get; set; }
    public decimal Difference => Counted - Expected;
}

// ---------------------------------------------------------------- Sales

public static class PaymentKinds
{
    public const string Cash = "Cash";
    public const string Udhaar = "Udhaar";
    /// <summary>Paid into a bank account or wallet (the account name is stored on the sale).</summary>
    public const string Account = "Account";
}

public class Sale : BaseEntity
{
    /// <summary>Device-prefixed number, e.g. C1-0001 or A1-0001.</summary>
    public string InvoiceNo { get; set; } = string.Empty;
    public DateTime SaleDate { get; set; } = DateTime.Now;
    public Guid? CustomerId { get; set; }
    public string CustomerName { get; set; } = "Walk-in";
    public string PaymentKind { get; set; } = PaymentKinds.Cash;
    public Guid? AccountId { get; set; }
    /// <summary>What shows as payment: Cash, Udhaar or the account name (e.g. JazzCash).</summary>
    public string PaymentLabel { get; set; } = "Cash";
    public string Counter { get; set; } = string.Empty;
    /// <summary>Who made the sale (logged-in user).</summary>
    public string CashierName { get; set; } = string.Empty;

    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Total { get; set; }
    public decimal Cost { get; set; }
    public decimal ValueExclTax { get; set; }
    public decimal SalesTax { get; set; }
    public decimal Profit => Total - Cost;

    // FBR
    public string FbrStatus { get; set; } = string.Empty; // "", Pending, Accepted, Rejected
    public string? FbrInvoiceNo { get; set; }
    public string? FbrMessage { get; set; }

    public List<SaleItem> Items { get; set; } = new();
}

public class SaleItem : BaseEntity
{
    public Guid SaleId { get; set; }
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitPrice { get; set; }
    public decimal CostPrice { get; set; }
    public decimal LineTotal { get; set; }

    // FBR (copied from the product at the time of sale)
    public string HsCode { get; set; } = string.Empty;
    public string FbrUnit { get; set; } = string.Empty;
    public string SaleType { get; set; } = SaleTypes.Standard;
    public decimal TaxRate { get; set; }
    public decimal RetailPrice { get; set; }
    public decimal ValueExclTax { get; set; }
    public decimal SalesTax { get; set; }
    public decimal Discount { get; set; }
}

public class SaleReturn : BaseEntity
{
    public Guid? SaleId { get; set; }
    public string InvoiceNo { get; set; } = string.Empty;
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Cash refund, Reduce customer udhaar, Exchange.</summary>
    public string Refund { get; set; } = "Cash refund";
    public DateTime Date { get; set; } = DateTime.Now;
}

/// <summary>Udhaar payment received from a customer.</summary>
public class CustomerPayment : BaseEntity
{
    public Guid CustomerId { get; set; }
    public decimal Amount { get; set; }
    public Guid AccountId { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
    public string? Note { get; set; }
}

// ---------------------------------------------------------------- Purchases

public class Purchase : BaseEntity
{
    public string PurchaseNo { get; set; } = string.Empty;
    public Guid SupplierId { get; set; }
    public string SupplierName { get; set; } = string.Empty;
    public Guid ProductId { get; set; }
    public string ProductName { get; set; } = string.Empty;
    public decimal Quantity { get; set; }
    public decimal UnitCost { get; set; }
    public decimal Amount { get; set; }
    /// <summary>Null when bought on credit (added to the supplier balance).</summary>
    public Guid? PaidFromAccountId { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
}

public class SupplierPayment : BaseEntity
{
    public Guid SupplierId { get; set; }
    public decimal Amount { get; set; }
    public Guid AccountId { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
}

// ---------------------------------------------------------------- System

/// <summary>Simple key/value settings stored in the database.</summary>
public class Setting
{
    public string Key { get; set; } = string.Empty;
    public string Value { get; set; } = string.Empty;
    /// <summary>When the value last changed (UTC): the newest change wins when shop-wide settings sync.</summary>
    public DateTime UpdatedAt { get; set; }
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
