using Microsoft.EntityFrameworkCore;
using Shop.Core.Models;
using Shop.Data;

namespace Shop.App.Data;

public record ProductRow(Product Product, decimal Stock)
{
    public bool IsLow => Stock <= Product.LowStockLevel;
}

public record CustomerRow(Customer Customer, decimal Balance);
public record SupplierRow(Supplier Supplier, decimal Balance);
public record AccountRow(Account Account, decimal Balance);
public record CartLine(Product Product, decimal Quantity);

/// <summary>
/// Everything the screens read and write. Each method opens the database, does its work and saves.
/// Totals are added up in memory (small shop data; SQLite has no decimal type).
/// </summary>
public static class ShopService
{
    // =========================================================== Products & stock

    public static List<string> Categories()
    {
        using var db = Db.Open();
        return db.Categories.Select(c => c.Name).ToList().OrderBy(n => n).ToList();
    }

    public static void AddCategory(string name)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        db.Categories.Add(new Category { Name = name });
        db.SaveChanges();
    }

    public static Dictionary<Guid, decimal> StockByProduct(ShopDbContext db) =>
        db.StockMovements.Select(m => new { m.ProductId, m.Quantity }).ToList()
            .GroupBy(m => m.ProductId).ToDictionary(g => g.Key, g => g.Sum(m => m.Quantity));

    public static List<ProductRow> Products(bool activeOnly = false)
    {
        using var db = Db.Open();
        var stock = StockByProduct(db);
        var q = db.Products.AsNoTracking();
        if (activeOnly) q = q.Where(p => p.IsActive);
        return q.ToList().OrderBy(p => p.Name)
            .Select(p => new ProductRow(p, stock.TryGetValue(p.Id, out var s) ? s : 0)).ToList();
    }

    /// <summary>Adds or updates a product. Opening stock is only used for a new product.</summary>
    public static void SaveProduct(Product product, decimal openingStock = 0)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        if (db.Products.Any(p => p.Id == product.Id))
        {
            db.Products.Update(product);
        }
        else
        {
            db.Products.Add(product);
            if (openingStock != 0)
                db.StockMovements.Add(new StockMovement { ProductId = product.Id, Quantity = openingStock, Type = StockMovementType.Opening, Note = "Opening stock" });
        }
        db.SaveChanges();
    }

    public static void DeleteProduct(Guid id)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var p = db.Products.Find(id);
        if (p != null) { db.Products.Remove(p); db.SaveChanges(); }
    }

    public static Purchase StockIn(Guid productId, Guid supplierId, decimal qty, decimal unitCost, Guid? paidFromAccountId)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var p = db.Products.Find(productId) ?? throw new InvalidOperationException("Product not found.");
        var s = db.Suppliers.Find(supplierId) ?? throw new InvalidOperationException("Supplier not found.");
        var purchase = new Purchase
        {
            PurchaseNo = $"P-{AppSettings.CounterCode}-{AppSettings.Next(db, "Purchase"):0000}", // device prefix: no clashes when synced
            SupplierId = s.Id, SupplierName = s.Name,
            ProductId = p.Id, ProductName = p.Name,
            Quantity = qty, UnitCost = unitCost, Amount = qty * unitCost,
            PaidFromAccountId = paidFromAccountId
        };
        db.Purchases.Add(purchase);
        db.StockMovements.Add(new StockMovement { ProductId = p.Id, Quantity = qty, Type = StockMovementType.Purchase, ReferenceId = purchase.Id, Note = $"From {s.Name}" });
        p.CostPrice = unitCost;
        if (paidFromAccountId is Guid acc)
            db.MoneyEntries.Add(new MoneyEntry { AccountId = acc, Amount = -purchase.Amount, Title = $"Purchase {purchase.PurchaseNo} – {s.Name}", Source = "Purchase", ReferenceId = purchase.Id });
        db.SaveChanges();
        return purchase;
    }

    public static void AdjustStock(Guid productId, decimal quantityToRemove, string reason)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        db.StockMovements.Add(new StockMovement { ProductId = productId, Quantity = -quantityToRemove, Type = StockMovementType.Adjustment, Note = reason });
        db.SaveChanges();
    }

    public static List<Purchase> Purchases()
    {
        using var db = Db.Open();
        return db.Purchases.AsNoTracking().OrderByDescending(p => p.Date).ToList();
    }

    // =========================================================== Customers, suppliers, employees

    public static List<CustomerRow> Customers()
    {
        using var db = Db.Open();
        var udhaar = db.Sales.Where(s => s.PaymentKind == PaymentKinds.Udhaar && s.CustomerId != null)
            .Select(s => new { s.CustomerId, s.Total }).ToList()
            .GroupBy(s => s.CustomerId!.Value).ToDictionary(g => g.Key, g => g.Sum(x => x.Total));
        var paid = db.CustomerPayments.Select(p => new { p.CustomerId, p.Amount }).ToList()
            .GroupBy(p => p.CustomerId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var returned = (from r in db.SaleReturns
                        join s in db.Sales on r.SaleId equals (Guid?)s.Id
                        where r.Refund == "Reduce customer udhaar" && s.CustomerId != null
                        select new { CustomerId = s.CustomerId!.Value, r.Amount }).ToList()
            .GroupBy(r => r.CustomerId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));

        return db.Customers.AsNoTracking().ToList().OrderBy(c => c.Name)
            .Select(c => new CustomerRow(c, c.OpeningBalance
                + udhaar.GetValueOrDefault(c.Id) - paid.GetValueOrDefault(c.Id) - returned.GetValueOrDefault(c.Id)))
            .ToList();
    }

    public static void SaveCustomer(Customer c)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        if (db.Customers.Any(x => x.Id == c.Id)) db.Customers.Update(c); else db.Customers.Add(c);
        db.SaveChanges();
    }

    public static void DeleteCustomer(Guid id)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var c = db.Customers.Find(id);
        if (c != null) { db.Customers.Remove(c); db.SaveChanges(); }
    }

    public static void ReceivePayment(Guid customerId, decimal amount, Guid accountId)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var c = db.Customers.Find(customerId) ?? throw new InvalidOperationException("Customer not found.");
        var pay = new CustomerPayment { CustomerId = customerId, Amount = amount, AccountId = accountId };
        db.CustomerPayments.Add(pay);
        db.MoneyEntries.Add(new MoneyEntry { AccountId = accountId, Amount = amount, Title = $"Udhaar received – {c.Name}", Source = "Payment", ReferenceId = pay.Id });
        db.SaveChanges();
    }

    public static List<SupplierRow> Suppliers()
    {
        using var db = Db.Open();
        var credit = db.Purchases.Where(p => p.PaidFromAccountId == null).Select(p => new { p.SupplierId, p.Amount }).ToList()
            .GroupBy(p => p.SupplierId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        var paid = db.SupplierPayments.Select(p => new { p.SupplierId, p.Amount }).ToList()
            .GroupBy(p => p.SupplierId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        return db.Suppliers.AsNoTracking().ToList().OrderBy(s => s.Name)
            .Select(s => new SupplierRow(s, s.OpeningBalance + credit.GetValueOrDefault(s.Id) - paid.GetValueOrDefault(s.Id)))
            .ToList();
    }

    public static void SaveSupplier(Supplier s)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        if (db.Suppliers.Any(x => x.Id == s.Id)) db.Suppliers.Update(s); else db.Suppliers.Add(s);
        db.SaveChanges();
    }

    public static void DeleteSupplier(Guid id)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var s = db.Suppliers.Find(id);
        if (s != null) { db.Suppliers.Remove(s); db.SaveChanges(); }
    }

    public static void PaySupplier(Guid supplierId, decimal amount, Guid accountId)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var s = db.Suppliers.Find(supplierId) ?? throw new InvalidOperationException("Supplier not found.");
        var pay = new SupplierPayment { SupplierId = supplierId, Amount = amount, AccountId = accountId };
        db.SupplierPayments.Add(pay);
        db.MoneyEntries.Add(new MoneyEntry { AccountId = accountId, Amount = -amount, Title = $"Paid to {s.Name}", Source = "SupplierPayment", ReferenceId = pay.Id });
        db.SaveChanges();
    }

    public static List<Employee> Employees()
    {
        using var db = Db.Open();
        return db.Employees.AsNoTracking().OrderBy(e => e.Name).ToList();
    }

    public static void SaveEmployee(Employee e)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        if (db.Employees.Any(x => x.Id == e.Id)) db.Employees.Update(e); else db.Employees.Add(e);
        db.SaveChanges();
    }

    public static void DeleteEmployee(Guid id)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var e = db.Employees.Find(id);
        if (e != null) { db.Employees.Remove(e); db.SaveChanges(); }
    }

    // =========================================================== Money

    public static List<AccountRow> Accounts()
    {
        using var db = Db.Open();
        var sums = db.MoneyEntries.Select(m => new { m.AccountId, m.Amount }).ToList()
            .GroupBy(m => m.AccountId).ToDictionary(g => g.Key, g => g.Sum(x => x.Amount));
        int Order(string kind) => kind switch { AccountKinds.Cash => 0, AccountKinds.Petty => 1, AccountKinds.Bank => 2, _ => 3 };
        return db.Accounts.AsNoTracking().ToList()
            .OrderBy(a => Order(a.Kind)).ThenBy(a => a.Name)
            .Select(a => new AccountRow(a, a.OpeningBalance + sums.GetValueOrDefault(a.Id))).ToList();
    }

    public static AccountRow CashAccount() => Accounts().First(a => a.Account.Kind == AccountKinds.Cash);
    public static AccountRow PettyAccount() => Accounts().First(a => a.Account.Kind == AccountKinds.Petty);

    /// <summary>Banks and wallets only (what a customer can pay into).</summary>
    public static List<AccountRow> BankAccounts() =>
        Accounts().Where(a => a.Account.Kind is AccountKinds.Bank or AccountKinds.Wallet).ToList();

    public static void SaveAccount(Account a)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        if (db.Accounts.Any(x => x.Id == a.Id)) db.Accounts.Update(a); else db.Accounts.Add(a);
        db.SaveChanges();
    }

    public static List<MoneyEntry> Entries(Guid accountId, DateTime from)
    {
        using var db = Db.Open();
        return db.MoneyEntries.AsNoTracking().Where(m => m.AccountId == accountId && m.Date >= from)
            .OrderBy(m => m.Date).ToList();
    }

    public static void Transfer(Guid fromId, Guid toId, decimal amount, string? note = null)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var from = db.Accounts.Find(fromId)!;
        var to = db.Accounts.Find(toId)!;
        var title = string.IsNullOrWhiteSpace(note) ? $"Transfer {from.Name} → {to.Name}" : note;
        db.MoneyEntries.Add(new MoneyEntry { AccountId = fromId, Amount = -amount, Title = title, Source = "Transfer" });
        db.MoneyEntries.Add(new MoneyEntry { AccountId = toId, Amount = amount, Title = title, Source = "Transfer" });
        db.SaveChanges();
    }

    public static void CashPaidOut(string title, decimal amount)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var cash = db.Accounts.First(a => a.Kind == AccountKinds.Cash);
        db.MoneyEntries.Add(new MoneyEntry { AccountId = cash.Id, Amount = -amount, Title = title, Source = "Other" });
        db.SaveChanges();
    }

    public static List<Expense> Expenses(DateTime from)
    {
        using var db = Db.Open();
        return db.Expenses.AsNoTracking().Where(e => e.Date >= from).OrderByDescending(e => e.Date).ToList();
    }

    public static void AddExpense(string type, string? note, decimal amount, Guid accountId)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var e = new Expense { Type = type, Note = note, Amount = amount, AccountId = accountId };
        db.Expenses.Add(e);
        db.MoneyEntries.Add(new MoneyEntry { AccountId = accountId, Amount = -amount, Title = e.Title, Source = "Expense", ReferenceId = e.Id });
        db.SaveChanges();
    }

    /// <summary>Records the day-end count; any shortage/excess is booked so the cash balance matches the count.</summary>
    public static CashClosing CloseDay(decimal counted)
    {
        Licence.EnsureCanWrite();
        var expected = CashAccount().Balance;
        using var db = Db.Open();
        var closing = new CashClosing { Date = DateTime.Today, Expected = expected, Counted = counted };
        db.CashClosings.Add(closing);
        var diff = counted - expected;
        if (diff != 0)
        {
            var cash = db.Accounts.First(a => a.Kind == AccountKinds.Cash);
            db.MoneyEntries.Add(new MoneyEntry { AccountId = cash.Id, Amount = diff, Title = diff > 0 ? "Cash excess at closing" : "Cash short at closing", Source = "Closing", ReferenceId = closing.Id });
        }
        db.SaveChanges();
        return closing;
    }

    public static CashClosing? LastClosing()
    {
        using var db = Db.Open();
        return db.CashClosings.AsNoTracking().OrderByDescending(c => c.CreatedAt).FirstOrDefault();
    }

    // =========================================================== Sales

    public static List<Sale> Sales(DateTime from, bool withItems = false)
    {
        using var db = Db.Open();
        var q = db.Sales.AsNoTracking().Where(s => s.SaleDate >= from);
        if (withItems) q = q.Include(s => s.Items);
        return q.OrderByDescending(s => s.SaleDate).ToList();
    }

    public static Sale? GetSale(Guid id)
    {
        using var db = Db.Open();
        return db.Sales.AsNoTracking().Include(s => s.Items).FirstOrDefault(s => s.Id == id);
    }

    /// <summary>Saves a sale: invoice, stock out, money in (cash or account). Udhaar adds to the customer balance.</summary>
    public static Sale CompleteSale(IReadOnlyList<CartLine> cart, decimal discount, string paymentKind, Guid? customerId, Guid? accountId)
    {
        Licence.EnsureCanWrite();
        if (cart.Count == 0) throw new InvalidOperationException("The cart is empty.");
        using var db = Db.Open();

        var subtotal = cart.Sum(c => c.Product.SalePrice * c.Quantity);
        discount = Math.Clamp(discount, 0, subtotal);

        var sale = new Sale
        {
            InvoiceNo = $"{AppSettings.CounterCode}-{AppSettings.Next(db, "Invoice"):0000}",
            SaleDate = DateTime.Now,
            PaymentKind = paymentKind,
            Counter = AppSettings.CounterName,
            CashierName = Auth.CurrentName,
            Subtotal = subtotal,
            Discount = discount,
            Total = subtotal - discount,
            FbrStatus = AppSettings.FbrOn ? "Pending" : ""
        };

        if (customerId is Guid cid)
        {
            var c = db.Customers.Find(cid);
            sale.CustomerId = cid;
            sale.CustomerName = c?.Name ?? "Customer";
        }

        if (paymentKind == PaymentKinds.Account && accountId is Guid aid)
        {
            sale.AccountId = aid;
            sale.PaymentLabel = db.Accounts.Find(aid)?.Name ?? "Bank";
        }
        else
        {
            sale.PaymentLabel = paymentKind;
        }

        // Lines: share the discount by value; split each line into value excl. tax + sales tax.
        decimal discountLeft = discount;
        for (int i = 0; i < cart.Count; i++)
        {
            var (p, qty) = (cart[i].Product, cart[i].Quantity);
            var lineTotal = p.SalePrice * qty;
            var lineDiscount = i == cart.Count - 1 ? discountLeft : Math.Round(subtotal == 0 ? 0 : discount * lineTotal / subtotal, 2);
            discountLeft -= lineDiscount;
            var net = lineTotal - lineDiscount;
            var excl = Math.Round(net / (1 + p.TaxRate / 100), 2);

            sale.Items.Add(new SaleItem
            {
                SaleId = sale.Id, ProductId = p.Id, ProductName = p.Name,
                Quantity = qty, UnitPrice = p.SalePrice, CostPrice = p.CostPrice, LineTotal = lineTotal,
                HsCode = p.HsCode, FbrUnit = p.FbrUnit, SaleType = p.SaleType, TaxRate = p.TaxRate,
                RetailPrice = p.RetailPrice, Discount = lineDiscount, ValueExclTax = excl, SalesTax = net - excl
            });
            db.StockMovements.Add(new StockMovement { ProductId = p.Id, Quantity = -qty, Type = StockMovementType.Sale, ReferenceId = sale.Id, Note = sale.InvoiceNo });
        }

        sale.Cost = sale.Items.Sum(i => i.CostPrice * i.Quantity);
        sale.ValueExclTax = sale.Items.Sum(i => i.ValueExclTax);
        sale.SalesTax = sale.Items.Sum(i => i.SalesTax);
        db.Sales.Add(sale);

        Guid? into = paymentKind switch
        {
            PaymentKinds.Cash => db.Accounts.First(a => a.Kind == AccountKinds.Cash).Id,
            PaymentKinds.Account => sale.AccountId,
            _ => null
        };
        if (into is Guid acc)
            db.MoneyEntries.Add(new MoneyEntry { AccountId = acc, Amount = sale.Total, Title = $"Sale {sale.InvoiceNo}", Source = "Sale", ReferenceId = sale.Id });

        db.SaveChanges();
        Sync.SyncService.Kick(); // send the bill to the shop's other devices soon
        return sale;
    }

    public static SaleReturn ReturnItem(Guid saleId, Guid productId, decimal qty, string refund)
    {
        Licence.EnsureCanWrite();
        using var db = Db.Open();
        var sale = db.Sales.Include(s => s.Items).First(s => s.Id == saleId);
        var item = sale.Items.First(i => i.ProductId == productId);
        if (qty > item.Quantity) throw new InvalidOperationException($"Only {item.Quantity:0.##} were sold on this bill.");
        var unitNet = (item.LineTotal - item.Discount) / item.Quantity;
        var ret = new SaleReturn
        {
            SaleId = saleId, InvoiceNo = sale.InvoiceNo, ProductId = productId, ProductName = item.ProductName,
            Quantity = qty, Amount = Math.Round(unitNet * qty, 2), Refund = refund
        };
        db.SaleReturns.Add(ret);
        db.StockMovements.Add(new StockMovement { ProductId = productId, Quantity = qty, Type = StockMovementType.SaleReturn, ReferenceId = ret.Id, Note = $"Return {sale.InvoiceNo}" });
        if (refund == "Cash refund")
        {
            var cash = db.Accounts.First(a => a.Kind == AccountKinds.Cash);
            db.MoneyEntries.Add(new MoneyEntry { AccountId = cash.Id, Amount = -ret.Amount, Title = $"Refund {sale.InvoiceNo} – {item.ProductName}", Source = "Refund", ReferenceId = ret.Id });
        }
        db.SaveChanges();
        return ret;
    }

    public static List<SaleReturn> Returns(DateTime from)
    {
        using var db = Db.Open();
        return db.SaleReturns.AsNoTracking().Where(r => r.Date >= from).OrderByDescending(r => r.Date).ToList();
    }

    // =========================================================== Periods

    public static readonly string[] Periods = { "Today", "Week", "Month" };

    public static DateTime PeriodStart(string period) => period switch
    {
        "Week" => DateTime.Today.AddDays(-6),
        "Month" => DateTime.Today.AddDays(-29),
        _ => DateTime.Today
    };

    public static string Rs(decimal v) => (v < 0 ? "-Rs " : "Rs ") + Math.Abs(v).ToString("N0");

    public static decimal ParseMoney(string? text) =>
        decimal.TryParse((text ?? "").Replace(",", "").Trim(), out var v) ? v : 0;
}
