using Shop.Core.Models;

namespace Shop.App.Data;

/// <summary>
/// Optional starter records so a new shop can try the app (Settings → "Add sample products").
/// Adds products, customers, suppliers and accounts only — never sales or invoices.
/// </summary>
public static class SampleData
{
    public static void Add()
    {
        foreach (var c in new[] { "Grocery", "Dairy", "Household", "Beverages" })
            if (!ShopService.Categories().Contains(c)) ShopService.AddCategory(c);

        void P(string name, string cat, string barcode, decimal cost, decimal price, decimal stock, string hs, string unit, string fbrUnit, string saleType = SaleTypes.Standard) =>
            ShopService.SaveProduct(new Product
            {
                Name = name, Category = cat, Barcode = barcode, CostPrice = cost, SalePrice = price, Unit = unit,
                HsCode = hs, FbrUnit = fbrUnit, SaleType = saleType, TaxRate = 18,
                RetailPrice = saleType == SaleTypes.ThirdSchedule ? price : 0
            }, stock);

        P("Sugar 1kg", "Grocery", "8964000123", 145, 160, 40, "1701.9910", "pcs", "KG");
        P("Cooking Oil 5L", "Grocery", "8964000456", 2480, 2650, 12, "1517.9010", "pcs", "Liter", SaleTypes.ThirdSchedule);
        P("Milk Pack 1L", "Dairy", "8964000789", 255, 280, 48, "0401.2000", "pcs", "Liter", SaleTypes.ThirdSchedule);
        P("Tea 475g", "Grocery", "8964001122", 1040, 1150, 22, "0902.3000", "pcs", "KG", SaleTypes.ThirdSchedule);
        P("Basmati Rice 5kg", "Grocery", "8964001455", 2200, 2400, 4, "1006.3010", "pcs", "KG");
        P("Washing Powder 1kg", "Household", "8964001788", 460, 520, 31, "3402.5000", "pcs", "KG", SaleTypes.ThirdSchedule);
        P("Yogurt 500g", "Dairy", "8964002011", 170, 190, 14, "0403.2000", "pcs", "KG");
        P("Mineral Water 1.5L", "Beverages", "8964002344", 95, 120, 60, "2201.1010", "pcs", "Liter", SaleTypes.ThirdSchedule);

        ShopService.SaveCustomer(new Customer { Name = "Ahmed Khan", Phone = "0300-0000001" });
        ShopService.SaveCustomer(new Customer { Name = "Bilal Traders", Phone = "0321-0000002", BuyerType = "Registered", NtnCnic = "7654321", Address = "Shah Alam Market, Lahore" });

        ShopService.SaveSupplier(new Supplier { Name = "City Wholesale", Phone = "042-0000001" });
        ShopService.SaveSupplier(new Supplier { Name = "Fresh Dairy Co.", Phone = "042-0000002" });

        ShopService.SaveAccount(new Account { Name = "JazzCash", Kind = AccountKinds.Wallet });
        ShopService.SaveAccount(new Account { Name = "Easypaisa", Kind = AccountKinds.Wallet });
    }
}
