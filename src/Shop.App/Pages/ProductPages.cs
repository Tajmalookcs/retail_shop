using Shop.App.Preview;

namespace Shop.App.Pages;

public class ProductsPage : HubPage
{
    public ProductsPage() : base("Products", "Add and manage the items you sell.", new List<HubOption>
    {
        new("Add Product", "Name, barcode, prices, unit, category", AddProductForm),
        new("Product List", "All products with price and stock", ProductList),
        new("Categories", "Group products (Grocery, Dairy…)", CategoryList),
    })
    { }

    public static Page AddProductForm() => new FormPage("Add Product", f =>
    {
        f.Text("name", "Product name", "e.g. Sugar 1kg");
        f.Text("barcode", "Barcode", "Scan or type", Keyboard.Numeric);
        f.Choice("category", "Category", Store.Categories);
        f.Choice("unit", "Unit", new[] { "pcs", "kg", "litre", "dozen", "pack" });
        f.Number("cost", "Cost price (Rs)");
        f.Number("price", "Sale price (Rs)");
        f.Number("opening", "Opening stock");
        f.Number("low", "Low stock alert at", "5");
        f.Section("FBR details");
        f.Text("hs", "HS code (PCT code)", "e.g. 1701.9910");
        f.Choice("fbrunit", "FBR unit", FbrInfo.Units);
        f.Choice("saletype", "Sale type", FbrInfo.SaleTypes);
        f.Number("rate", "Sales tax rate %", "18");
        f.Number("retail", "Printed retail price (3rd Schedule only)");
    }, "Save product", f =>
    {
        if (f.Get("name").Length == 0) return "Please enter the product name.";
        if (f.Money("price") <= 0) return "Please enter the sale price.";
        Store.Products.Add(new PProduct
        {
            Name = f.Get("name"),
            Barcode = f.Get("barcode"),
            Category = f.Get("category"),
            Unit = f.Get("unit"),
            Cost = f.Money("cost"),
            Price = f.Money("price"),
            Stock = f.Money("opening"),
            LowLevel = f.Get("low").Length == 0 ? 5 : f.Money("low"),
            HsCode = f.Get("hs"),
            FbrUnit = f.Get("fbrunit"),
            SaleType = f.Get("saletype"),
            TaxRate = f.Get("rate").Length == 0 ? 18 : f.Money("rate"),
            RetailPrice = f.Money("retail")
        });
        return null;
    });

    public static Page ProductList() => new ListPage("Product List",
        () => Store.Products.OrderBy(p => p.Name).Select(p =>
            new RowData(p.Name, $"{p.Category} · HS {p.HsCode} · {p.TaxRate:0}% · {ShortSaleType(p.SaleType)}", Store.Rs(p.Price), $"{p.Stock:0} {p.Unit}", p.IsLow)),
        "+ Add Product", AddProductForm,
        () => $"{Store.Products.Count} products");

    public static string ShortSaleType(string saleType) => saleType switch
    {
        FbrInfo.ThirdSchedule => "3rd Schedule",
        FbrInfo.ReducedRate => "Reduced rate",
        _ => "Standard"
    };

    public static Page CategoryList() => new ListPage("Categories",
        () => Store.Categories.Select(c =>
            new RowData(c, $"{Store.Products.Count(p => p.Category == c)} products", "")),
        "+ Add Category", () => new FormPage("Add Category", f => f.Text("name", "Category name", "e.g. Snacks"), "Save category", f =>
        {
            if (f.Get("name").Length == 0) return "Please enter a name.";
            Store.Categories.Add(f.Get("name"));
            return null;
        }));
}

public class StockPage : HubPage
{
    public StockPage() : base("Stock", "Stock goes up with Stock In and down with every sale.", new List<HubOption>
    {
        new("Stock In", "Add stock received from a supplier", StockInForm),
        new("Total Stock", "Current quantity and value of every product", TotalStock),
        new("Low Stock", "Items at or below their alert level", LowStock),
        new("Stock Adjustment", "Damaged, expired or counting difference", AdjustForm),
    })
    { }

    public static Page StockInForm() => new FormPage("Stock In", f =>
    {
        f.Choice("product", "Product", Store.Products.Select(p => p.Name));
        f.Choice("supplier", "Supplier", Store.Suppliers.Select(s => s.Name));
        f.Number("qty", "Quantity received");
        f.Number("cost", "Cost price per unit (Rs)");
        f.Choice("paid", "Payment", new[] { "On credit (supplier balance)", "Paid cash", "Paid from bank" });
    }, "Add stock", f =>
    {
        var p = Store.Products.FirstOrDefault(x => x.Name == f.Get("product"));
        var qty = f.Money("qty");
        if (p == null || qty <= 0) return "Choose a product and enter quantity.";
        var cost = f.Money("cost") > 0 ? f.Money("cost") : p.Cost;
        p.Stock += qty;
        p.Cost = cost;
        var amount = qty * cost;
        Store.Purchases.Add(new PPurchase { No = Store.NextPurchaseNo(), Supplier = f.Get("supplier"), Product = p.Name, Qty = qty, Amount = amount });
        var s = Store.Suppliers.FirstOrDefault(x => x.Name == f.Get("supplier"));
        if (f.Get("paid").StartsWith("On credit") && s != null) s.Balance += amount;
        if (f.Get("paid") == "Paid cash") Store.CashOut.Add(new PEntry { Title = $"Purchase {p.Name}", Amount = amount });
        return null;
    });

    public static Page TotalStock() => new ListPage("Total Stock",
        () => Store.Products.OrderBy(p => p.Name).Select(p =>
            new RowData(p.Name, $"Value {Store.Rs(p.Stock * p.Cost)}", "", $"{p.Stock:0} {p.Unit}", p.IsLow)),
        summary: () => $"Stock value at cost: {Store.Rs(Store.Products.Sum(p => p.Stock * p.Cost))}");

    public static Page LowStock() => new ListPage("Low Stock",
        () => Store.Products.Where(p => p.IsLow).Select(p =>
            new RowData(p.Name, $"Alert at {p.LowLevel:0}", "", $"{p.Stock:0} left", true)),
        "+ Stock In", StockInForm);

    public static Page AdjustForm() => new FormPage("Stock Adjustment", f =>
    {
        f.Choice("product", "Product", Store.Products.Select(p => p.Name));
        f.Choice("reason", "Reason", new[] { "Damaged", "Expired", "Counting difference", "Own use" });
        f.Number("qty", "Quantity to remove (use minus to add)");
    }, "Save adjustment", f =>
    {
        var p = Store.Products.FirstOrDefault(x => x.Name == f.Get("product"));
        if (p == null || f.Money("qty") == 0) return "Choose a product and enter quantity.";
        p.Stock -= f.Money("qty");
        return null;
    });
}

public class PurchasesPage : BasePage
{
    public PurchasesPage() : base("Purchases") { }

    protected override void Build()
    {
        Add(Ui.H1("Purchases"));
        Add(Ui.Small("Every Stock In from a supplier is recorded here."));
        Add(Ui.Primary("+ New Purchase (Stock In)", async (_, _) => await Go(StockPage.StockInForm())));
        foreach (var p in Store.Purchases.OrderByDescending(p => p.Date))
            Add(Ui.Row(new RowData($"{p.No} · {p.Supplier}", $"{p.Product} × {p.Qty:0} · {p.Date:d MMM}", Store.Rs(p.Amount))));
    }
}

public class SuppliersPage : HubPage
{
    public SuppliersPage() : base("Suppliers", "People you buy stock from, and what you owe them.", new List<HubOption>
    {
        new("Add Supplier", "Name, phone, opening balance", AddSupplierForm),
        new("Supplier List", "All suppliers with balance due", SupplierList),
        new("Pay Supplier", "Record a payment by cash or bank", PayForm),
    })
    { }

    public static Page AddSupplierForm() => new FormPage("Add Supplier", f =>
    {
        f.Text("name", "Supplier name");
        f.Text("phone", "Phone", "03xx-xxxxxxx", Keyboard.Telephone);
        f.Number("balance", "Opening balance we owe (Rs)");
    }, "Save supplier", f =>
    {
        if (f.Get("name").Length == 0) return "Please enter the supplier name.";
        Store.Suppliers.Add(new PSupplier { Name = f.Get("name"), Phone = f.Get("phone"), Balance = f.Money("balance") });
        return null;
    });

    public static Page SupplierList() => new ListPage("Supplier List",
        () => Store.Suppliers.Select(s => new RowData(s.Name, s.Phone, Store.Rs(s.Balance), s.Balance > 0 ? "We owe" : "Clear", s.Balance > 0)),
        "+ Add Supplier", AddSupplierForm,
        () => $"Total we owe: {Store.Rs(Store.Suppliers.Sum(s => s.Balance))}");

    public static Page PayForm() => new FormPage("Pay Supplier", f =>
    {
        f.Choice("supplier", "Supplier", Store.Suppliers.Select(s => $"{s.Name}"));
        f.Number("amount", "Amount (Rs)");
        f.Choice("from", "Paid from", new[] { "Cash in hand" }.Concat(Store.Accounts.Select(a => a.Name)));
    }, "Save payment", f =>
    {
        var s = Store.Suppliers.FirstOrDefault(x => x.Name == f.Get("supplier"));
        var amt = f.Money("amount");
        if (s == null || amt <= 0) return "Choose a supplier and enter amount.";
        s.Balance -= amt;
        if (f.Get("from") == "Cash in hand") Store.CashOut.Add(new PEntry { Title = $"Paid to {s.Name}", Amount = amt });
        else { var a = Store.Accounts.First(x => x.Name == f.Get("from")); a.Balance -= amt; }
        return null;
    });
}

public class ReturnsPage : FormPage
{
    public ReturnsPage() : base("Returns", f =>
    {
        f.Choice("bill", "Bill number", Store.Bills.OrderByDescending(b => b.Time).Select(b => $"{b.No} · {Store.Rs(b.Amount)}"));
        f.Choice("product", "Product returned", Store.Products.Select(p => p.Name));
        f.Number("qty", "Quantity", "1");
        f.Choice("refund", "Refund", new[] { "Cash refund", "Reduce customer udhaar", "Exchange" });
    }, "Save return", f =>
    {
        var p = Store.Products.FirstOrDefault(x => x.Name == f.Get("product"));
        var qty = f.Money("qty");
        if (p == null || qty <= 0) return "Choose a product and enter quantity.";
        p.Stock += qty;
        if (f.Get("refund") == "Cash refund") Store.CashOut.Add(new PEntry { Title = $"Refund {p.Name}", Amount = p.Price * qty });
        return null;
    })
    { }
}
