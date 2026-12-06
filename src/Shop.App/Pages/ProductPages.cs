using Shop.App.Data;
using Shop.App.UI;
using Shop.Core.Models;
using static Shop.App.Data.ShopService;

namespace Shop.App.Pages;

/// <summary>FBR choices used on product and customer forms.</summary>
public static class FbrLists
{
    public static readonly string[] Units =
    {
        "Numbers, pieces, units", "KG", "Liter", "Dozen", "Pair", "Meter", "Square Metre", "Gram"
    };

    public static readonly string[] Provinces =
    {
        "Punjab", "Sindh", "Khyber Pakhtunkhwa", "Balochistan", "Islamabad Capital Territory",
        "Gilgit-Baltistan", "Azad Jammu and Kashmir"
    };
}

public class ProductsPage : HubPage
{
    public ProductsPage() : base("Products", "Add and manage the items you sell.", new List<HubOption>
    {
        new("Add Product", "Name, barcode, prices, unit, category, FBR details", () => ProductForm(null)),
        new("Product List", "All products with price and stock (tap to edit)", ProductList),
        new("Categories", "Group products (Grocery, Dairy…)", CategoryList),
    })
    { }

    /// <summary>
    /// Add (product = null) or edit a product. <paramref name="barcode"/> pre-fills a new product's barcode
    /// (Sale screen: scanned code not found); <paramref name="onSaved"/> runs after a successful save.
    /// </summary>
    public static Page ProductForm(Product? product, string? barcode = null, Action<Product>? onSaved = null)
    {
        var isNew = product == null;
        var p = product ?? new Product { Barcode = barcode };
        var categories = new[] { "(none)" }.Concat(Categories()).ToList();

        return new FormPage(isNew ? "Add Product" : "Edit Product", f =>
        {
            f.Text("name", "Product name", "e.g. Sugar 1kg", value: p.Name);
            // Phone: camera button scans the barcode into the box (warns if another product has it).
            var camera = CameraScanner.Available ? CameraScanner.Button(async () =>
            {
                var code = await CameraScanner.ScanOnceAsync(f.Navigation);
                if (code == null) return;
                if (f.EntryFor("barcode") is Entry box) box.Text = code;
                var other = Products(activeOnly: false).FirstOrDefault(x => x.Product.Barcode == code && x.Product.Id != p.Id);
                if (other != null)
                    await f.DisplayAlert("Barcode already used", $"\"{other.Product.Name}\" already has barcode {code}. Check before saving.", "OK");
            }) : null;
            f.Text("barcode", "Barcode", "Scan or type", Keyboard.Numeric, p.Barcode, camera);
            f.Choice("category", "Category", categories, string.IsNullOrEmpty(p.Category) ? "(none)" : p.Category);
            f.Choice("unit", "Unit", new[] { "pcs", "kg", "litre", "dozen", "pack", "meter" }, p.Unit);
            f.Text("cost", "Cost price (Rs)", "0", Keyboard.Numeric, isNew ? null : p.CostPrice.ToString("0.##"));
            f.Text("price", "Sale price incl. tax (Rs)", "0", Keyboard.Numeric, isNew ? null : p.SalePrice.ToString("0.##"));
            if (isNew) f.Number("opening", "Opening stock");
            f.Text("low", "Low stock alert at", "5", Keyboard.Numeric, p.LowStockLevel.ToString("0.##"));
            f.Section("FBR details");
            f.Text("hs", "HS code (PCT code)", "e.g. 1701.9910", value: p.HsCode);
            f.Choice("fbrunit", "FBR unit", FbrLists.Units, p.FbrUnit);
            f.Choice("saletype", "Sale type", SaleTypes.All, p.SaleType);
            f.Text("rate", "Sales tax rate %", "18", Keyboard.Numeric, p.TaxRate.ToString("0.##"));
            f.Text("retail", "Printed retail price (3rd Schedule only)", "0", Keyboard.Numeric, p.RetailPrice > 0 ? p.RetailPrice.ToString("0.##") : null);
        }, "Save product", f =>
        {
            if (f.Get("name").Length == 0) return "Please enter the product name.";
            if (f.Money("price") <= 0) return "Please enter the sale price.";
            p.Name = f.Get("name");
            p.Barcode = f.Get("barcode").Length > 0 ? f.Get("barcode") : null;
            p.Category = f.Get("category") == "(none)" ? "" : f.Get("category");
            p.Unit = f.Get("unit");
            p.CostPrice = f.Money("cost");
            p.SalePrice = f.Money("price");
            p.LowStockLevel = f.Get("low").Length == 0 ? 5 : f.Money("low");
            p.HsCode = f.Get("hs");
            p.FbrUnit = f.Get("fbrunit");
            p.SaleType = f.Get("saletype");
            p.TaxRate = f.Get("rate").Length == 0 ? 18 : f.Money("rate");
            p.RetailPrice = f.Money("retail");
            if (p.SaleType == SaleTypes.ThirdSchedule && p.RetailPrice <= 0)
                return "3rd Schedule goods need the printed retail price.";
            SaveProduct(p, isNew ? f.Money("opening") : 0);
            onSaved?.Invoke(p);
            return null;
        }, isNew ? null : () => { DeleteProduct(p.Id); return null; });
    }

    public static Page ProductList() => new ListPage("Product List",
        () => Products().Select(r => new RowData(r.Product.Name,
                $"{(r.Product.Category.Length > 0 ? r.Product.Category + " · " : "")}HS {(r.Product.HsCode.Length > 0 ? r.Product.HsCode : "—")} · {r.Product.TaxRate:0.##}% · {SaleTypes.Short(r.Product.SaleType)}",
                Rs(r.Product.SalePrice), $"{r.Stock:0.##} {r.Product.Unit}", r.IsLow)
            { Open = () => ProductForm(r.Product) }),
        "+ Add Product", () => ProductForm(null),
        () => $"{Products().Count} products");

    public static Page CategoryList() => new ListPage("Categories",
        () =>
        {
            var products = Products();
            return Categories().Select(c => new RowData(c, $"{products.Count(p => p.Product.Category == c)} products", ""));
        },
        "+ Add Category", () => new FormPage("Add Category", f => f.Text("name", "Category name", "e.g. Snacks"), "Save category", f =>
        {
            var name = f.Get("name");
            if (name.Length == 0) return "Please enter a name.";
            if (Categories().Contains(name, StringComparer.OrdinalIgnoreCase)) return "This category already exists.";
            AddCategory(name);
            return null;
        }));
}

public class StockPage : HubPage
{
    public StockPage() : base("Stock", "Stock goes up with Stock In and returns, and down with every sale.", new List<HubOption>
    {
        new("Stock In", "Add stock received from a supplier", StockInForm),
        new("Total Stock", "Current quantity and value of every product", TotalStock),
        new("Low Stock", "Items at or below their alert level", LowStock),
        new("Stock Adjustment", "Damaged, expired or counting difference", AdjustForm),
    })
    { }

    /// <summary>"On credit" plus every account money can be paid from.</summary>
    private static (List<string> Names, List<Guid?> Ids) PaySources(string creditLabel)
    {
        var accounts = Accounts();
        var names = new List<string> { creditLabel };
        var ids = new List<Guid?> { null };
        foreach (var a in accounts) { names.Add($"Paid from {a.Account.Name}"); ids.Add(a.Account.Id); }
        return (names, ids);
    }

    public static Page StockInForm()
    {
        var products = Products();
        var suppliers = Suppliers();
        var (payNames, payIds) = PaySources("On credit (add to supplier balance)");
        return new FormPage("Stock In", f =>
        {
            if (products.Count == 0 || suppliers.Count == 0)
                f.Note("You need at least one product and one supplier first.");
            f.Choice("product", "Product", products.Select(p => $"{p.Product.Name} (now {p.Stock:0.##})"));
            f.Choice("supplier", "Supplier", suppliers.Select(s => s.Supplier.Name));
            f.Number("qty", "Quantity received");
            f.Number("cost", "Cost price per unit (Rs) – leave empty to keep current");
            f.Choice("paid", "Payment", payNames);
        }, "Add stock", f =>
        {
            if (f.Index("product") < 0) return "Please add a product first.";
            if (f.Index("supplier") < 0) return "Please add a supplier first.";
            var p = products[f.Index("product")].Product;
            var qty = f.Money("qty");
            if (qty <= 0) return "Please enter the quantity.";
            var cost = f.Money("cost") > 0 ? f.Money("cost") : p.CostPrice;
            StockIn(p.Id, suppliers[f.Index("supplier")].Supplier.Id, qty, cost, payIds[Math.Max(0, f.Index("paid"))]);
            return null;
        });
    }

    public static Page TotalStock() => new ListPage("Total Stock",
        () => Products().Select(r => new RowData(r.Product.Name, $"Value {Rs(r.Stock * r.Product.CostPrice)}", "", $"{r.Stock:0.##} {r.Product.Unit}", r.IsLow)
            { Open = () => ProductsPage.ProductForm(r.Product) }),
        summary: () => $"Stock value at cost: {Rs(Products().Sum(r => r.Stock * r.Product.CostPrice))}");

    public static Page LowStock() => new ListPage("Low Stock",
        () => Products().Where(r => r.IsLow).Select(r => new RowData(r.Product.Name, $"Alert at {r.Product.LowStockLevel:0.##}", "", $"{r.Stock:0.##} left", true)),
        "+ Stock In", StockInForm);

    public static Page AdjustForm()
    {
        var products = Products();
        return new FormPage("Stock Adjustment", f =>
        {
            f.Choice("product", "Product", products.Select(p => $"{p.Product.Name} (now {p.Stock:0.##})"));
            f.Choice("reason", "Reason", new[] { "Damaged", "Expired", "Counting difference", "Own use" });
            f.Number("qty", "Quantity to remove (use minus to add)");
        }, "Save adjustment", f =>
        {
            if (f.Index("product") < 0) return "Please add a product first.";
            var qty = f.Money("qty");
            if (qty == 0) return "Please enter the quantity.";
            AdjustStock(products[f.Index("product")].Product.Id, qty, f.Get("reason"));
            return null;
        });
    }
}

public class PurchasesPage : BasePage
{
    public PurchasesPage() : base("Purchases") { }

    protected override void Build()
    {
        Add(Ui.H1("Purchases"));
        Add(Ui.Small("Every Stock In from a supplier is recorded here."));
        Add(Ui.Primary("+ New Purchase (Stock In)", async (_, _) => await Go(StockPage.StockInForm())));
        var list = Purchases();
        if (list.Count == 0) Add(Ui.Small("No purchases yet."));
        foreach (var p in list.Take(200))
            Add(Ui.Row(new RowData($"{p.PurchaseNo} · {p.SupplierName}", $"{p.ProductName} × {p.Quantity:0.##} @ {Rs(p.UnitCost)} · {p.Date:d MMM yyyy}",
                Rs(p.Amount), p.PaidFromAccountId == null ? "Credit" : "Paid", p.PaidFromAccountId == null)));
    }
}

public class SuppliersPage : HubPage
{
    public SuppliersPage() : base("Suppliers", "People you buy stock from, and what you owe them.", new List<HubOption>
    {
        new("Add Supplier", "Name, phone, opening balance", () => SupplierForm(null)),
        new("Supplier List", "All suppliers with balance due (tap to edit)", SupplierList),
        new("Pay Supplier", "Record a payment by cash or bank", PayForm),
    })
    { }

    public static Page SupplierForm(Supplier? supplier)
    {
        var isNew = supplier == null;
        var s = supplier ?? new Supplier();
        return new FormPage(isNew ? "Add Supplier" : "Edit Supplier", f =>
        {
            f.Text("name", "Supplier name", value: s.Name);
            f.Text("phone", "Phone", "03xx-xxxxxxx", Keyboard.Telephone, s.Phone);
            f.Text("address", "Address", value: s.Address);
            f.Text("balance", "Opening balance we owe (Rs)", "0", Keyboard.Numeric, isNew ? null : s.OpeningBalance.ToString("0.##"));
        }, "Save supplier", f =>
        {
            if (f.Get("name").Length == 0) return "Please enter the supplier name.";
            s.Name = f.Get("name");
            s.Phone = f.Get("phone");
            s.Address = f.Get("address");
            s.OpeningBalance = f.Money("balance");
            SaveSupplier(s);
            return null;
        }, isNew ? null : () => { DeleteSupplier(s.Id); return null; });
    }

    public static Page SupplierList() => new ListPage("Supplier List",
        () => Suppliers().Select(r => new RowData(r.Supplier.Name, r.Supplier.Phone ?? "", Rs(r.Balance), r.Balance > 0 ? "We owe" : "Clear", r.Balance > 0)
            { Open = () => SupplierForm(r.Supplier) }),
        "+ Add Supplier", () => SupplierForm(null),
        () => $"Total we owe: {Rs(Suppliers().Sum(s => s.Balance))}");

    public static Page PayForm()
    {
        var suppliers = Suppliers();
        var accounts = Accounts();
        return new FormPage("Pay Supplier", f =>
        {
            f.Choice("supplier", "Supplier", suppliers.Select(s => $"{s.Supplier.Name} (owe {Rs(s.Balance)})"));
            f.Number("amount", "Amount (Rs)");
            f.Choice("from", "Paid from", accounts.Select(a => $"{a.Account.Name} ({Rs(a.Balance)})"));
        }, "Save payment", f =>
        {
            if (f.Index("supplier") < 0) return "Please add a supplier first.";
            var amt = f.Money("amount");
            if (amt <= 0) return "Please enter the amount.";
            PaySupplier(suppliers[f.Index("supplier")].Supplier.Id, amt, accounts[Math.Max(0, f.Index("from"))].Account.Id);
            return null;
        });
    }
}

/// <summary>Returns: pick a recent bill, then the item to return.</summary>
public class ReturnsPage : BasePage
{
    private string _search = "";

    public ReturnsPage() : base("Returns") { }

    protected override void Build()
    {
        Add(Ui.H1("Returns"));
        Add(Ui.Small("Find the bill, then tap the item the customer is returning."));
        var search = Ui.Input("Bill number, e.g. C1-0012, then press Enter");
        search.Text = _search;
        search.Completed += (_, _) => { _search = search.Text?.Trim() ?? ""; ClearPage(); Build(); };
        Add(Ui.SearchBox(search));

        var bills = Sales(DateTime.Today.AddDays(-30))
            .Where(s => _search.Length == 0 || s.InvoiceNo.Contains(_search, StringComparison.OrdinalIgnoreCase))
            .Take(30).ToList();
        Add(Ui.H2(_search.Length == 0 ? "Recent bills (last 30 days)" : "Matching bills"));
        if (bills.Count == 0) Add(Ui.Small("No bills found."));
        foreach (var b in bills)
        {
            var id = b.Id;
            Add(Ui.Row(new RowData(b.InvoiceNo, $"{b.SaleDate:d MMM, h:mm tt} · {b.CustomerName} · {b.PaymentLabel}", Rs(b.Total)),
                () => Go(new ReturnBillPage(id))));
        }

        var returns = ShopService.Returns(DateTime.Today.AddDays(-30));
        if (returns.Count > 0)
        {
            Add(Ui.H2("Recent returns"));
            foreach (var r in returns.Take(20))
                Add(Ui.Row(new RowData($"{r.ProductName} × {r.Quantity:0.##}", $"{r.InvoiceNo} · {r.Date:d MMM} · {r.Refund}", Rs(r.Amount))));
        }
    }
}

public class ReturnBillPage : BasePage
{
    private readonly Guid _saleId;

    public ReturnBillPage(Guid saleId) : base("Return items")
    {
        _saleId = saleId;
    }

    protected override void Build()
    {
        var sale = GetSale(_saleId);
        if (sale == null) { Add(Ui.Small("Bill not found.")); return; }
        Add(Ui.H1($"Return from {sale.InvoiceNo}"));
        Add(Ui.Small($"{sale.SaleDate:d MMM yyyy, h:mm tt} · {sale.CustomerName} · {sale.PaymentLabel}"));
        foreach (var item in sale.Items)
        {
            var i = item;
            Add(Ui.Row(new RowData(i.ProductName, $"Sold {i.Quantity:0.##} × {Rs(i.UnitPrice)}", Rs(i.LineTotal - i.Discount), "Return", false),
                async () =>
                {
                    var text = await DisplayPromptAsync("Return", $"How many {i.ProductName}?", "Next", "Cancel", initialValue: "1", keyboard: Keyboard.Numeric);
                    if (text == null) return;
                    var qty = ParseMoney(text);
                    if (qty <= 0) return;
                    var options = sale.CustomerId != null && sale.PaymentKind == PaymentKinds.Udhaar
                        ? new[] { "Reduce customer udhaar", "Cash refund", "Exchange" }
                        : new[] { "Cash refund", "Exchange" };
                    var refund = await DisplayActionSheet("Refund how?", "Cancel", null, options);
                    if (refund == null || refund == "Cancel") return;
                    try
                    {
                        var r = ReturnItem(sale.Id, i.ProductId, qty, refund);
                        await Info($"Returned {qty:0.##} × {i.ProductName} ({Rs(r.Amount)}). Stock updated.");
                    }
                    catch (Exception ex) { await Info(ex.Message); }
                }));
        }
    }
}
