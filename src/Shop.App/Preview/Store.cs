namespace Shop.App.Preview;

// PREVIEW ONLY: everything here lives in memory and is lost when the app closes.
// The real version will use Shop.Data (SQLite + EF Core).

public class PProduct
{
    public string Name { get; set; } = "";
    public string Category { get; set; } = "";
    public string Barcode { get; set; } = "";
    public string Unit { get; set; } = "pcs";
    public decimal Cost { get; set; }
    public decimal Price { get; set; }
    public decimal Stock { get; set; }
    public decimal LowLevel { get; set; } = 5;
    public bool IsLow => Stock <= LowLevel;
}

public class PCustomer
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public decimal Udhaar { get; set; }
}

public class PSupplier
{
    public string Name { get; set; } = "";
    public string Phone { get; set; } = "";
    public decimal Balance { get; set; }
}

public class PBill
{
    public string No { get; set; } = "";
    public DateTime Time { get; set; } = DateTime.Now;
    public string Customer { get; set; } = "Walk-in";
    public string Payment { get; set; } = "Cash";
    public int Items { get; set; }
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal Amount { get; set; }
    public decimal Profit { get; set; }
    public List<PLine> Lines { get; set; } = new();
}

public class PLine
{
    public string Product { get; set; } = "";
    public decimal Qty { get; set; }
    public decimal Price { get; set; }
    public decimal Cost { get; set; }
    public decimal Total => Qty * Price;
}

public class PEntry
{
    public string Title { get; set; } = "";
    public decimal Amount { get; set; }
    public DateTime Time { get; set; } = DateTime.Now;
}

public class PAccount
{
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "Bank";
    public string Number { get; set; } = "";
    public decimal Balance { get; set; }
}

public class PEmployee
{
    public string Name { get; set; } = "";
    public string Role { get; set; } = "";
    public string Phone { get; set; } = "";
}

public class PPurchase
{
    public string No { get; set; } = "";
    public string Supplier { get; set; } = "";
    public string Product { get; set; } = "";
    public decimal Qty { get; set; }
    public decimal Amount { get; set; }
    public DateTime Date { get; set; } = DateTime.Now;
}

public static class Store
{
    // Settings
    // Mock business name and logo initials for the preview.
    public static string ShopName { get; set; } = "Al-Noor Mart";
    public static string LogoInitials => string.Concat(ShopName.Split(new[] { ' ', '-' }, StringSplitOptions.RemoveEmptyEntries).Take(2).Select(w => char.ToUpperInvariant(w[0])));
    public static bool MultiCounter { get; set; }
    public static string CounterName { get; set; } = "Main Counter";
    public static bool IsMainCounter { get; set; } = true;
    public static string ReceiptFooter { get; set; } = "Thank you for shopping!";

    public static string SaleMenuTitle => MultiCounter ? $"Sale – {CounterName}" : "Sale (POS)";

    public static List<string> Categories { get; } = new() { "Grocery", "Dairy", "Household", "Beverages" };

    public static List<PProduct> Products { get; } = new()
    {
        new() { Name = "Sugar 1kg", Category = "Grocery", Barcode = "8964000123", Cost = 145, Price = 160, Stock = 5 },
        new() { Name = "Cooking Oil 5L", Category = "Grocery", Barcode = "8964000456", Cost = 2480, Price = 2650, Stock = 3 },
        new() { Name = "Milk Pack 1L", Category = "Dairy", Barcode = "8964000789", Cost = 255, Price = 280, Stock = 48 },
        new() { Name = "Tea 475g", Category = "Grocery", Barcode = "8964001122", Cost = 1040, Price = 1150, Stock = 22 },
        new() { Name = "Basmati Rice 5kg", Category = "Grocery", Barcode = "8964001455", Cost = 2200, Price = 2400, Stock = 2 },
        new() { Name = "Washing Powder 1kg", Category = "Household", Barcode = "8964001788", Cost = 460, Price = 520, Stock = 31 },
        new() { Name = "Yogurt 500g", Category = "Dairy", Barcode = "8964002011", Cost = 170, Price = 190, Stock = 14 },
        new() { Name = "Mineral Water 1.5L", Category = "Beverages", Barcode = "8964002344", Cost = 95, Price = 120, Stock = 60 },
    };

    public static List<PCustomer> Customers { get; } = new()
    {
        new() { Name = "Ahmed Khan", Phone = "0300-0000001", Udhaar = 3560 },
        new() { Name = "Bilal Traders", Phone = "0321-0000002", Udhaar = 12400 },
        new() { Name = "Sara Bibi", Phone = "0333-0000003", Udhaar = 0 },
    };

    public static List<PSupplier> Suppliers { get; } = new()
    {
        new() { Name = "City Wholesale", Phone = "042-0000001", Balance = 18500 },
        new() { Name = "Fresh Dairy Co.", Phone = "042-0000002", Balance = 4200 },
    };

    // 30 days of generated sample bills (same every run) so invoices and reports have real-looking data.
    public static List<PBill> Bills { get; } = new();

    public static List<PEntry> Expenses { get; } = new()
    {
        new() { Title = "Shop rent", Amount = 35000, Time = DateTime.Today.AddDays(-28) },
        new() { Title = "Salaries – Ali, Usman", Amount = 52000, Time = DateTime.Today.AddDays(-27) },
        new() { Title = "Internet bill", Amount = 2500, Time = DateTime.Today.AddDays(-21) },
        new() { Title = "Transport – stock delivery", Amount = 1800, Time = DateTime.Today.AddDays(-15) },
        new() { Title = "Repairs – freezer", Amount = 4200, Time = DateTime.Today.AddDays(-9) },
        new() { Title = "Shopping bags", Amount = 1500, Time = DateTime.Today.AddDays(-5) },
        new() { Title = "Electricity bill", Amount = 6500, Time = DateTime.Today.AddDays(-2) },
    };

    private static int _billNo;

    static Store()
    {
        var rnd = new Random(42);
        string[] udhaarCustomers = { "Ahmed Khan", "Bilal Traders", "Sara Bibi" };
        for (int day = 29; day >= 0; day--)
        {
            var date = DateTime.Today.AddDays(-day);
            int count = rnd.Next(8, 15);
            double lastHour = day == 0 ? Math.Max(9.5, DateTime.Now.Hour + DateTime.Now.Minute / 60.0) : 21;
            var times = Enumerable.Range(0, count).Select(_ => 9 + rnd.NextDouble() * (lastHour - 9)).OrderBy(h => h).ToList();
            foreach (var hour in times)
            {
                var bill = new PBill { No = $"A1-{++_billNo:0000}", Time = date.AddHours(hour) };
                int lines = rnd.Next(1, 5);
                foreach (var p in Products.OrderBy(_ => rnd.Next()).Take(lines))
                    bill.Lines.Add(new PLine { Product = p.Name, Qty = rnd.Next(1, 4), Price = p.Price, Cost = p.Cost });

                int pay = rnd.Next(100);
                if (pay < 12) { bill.Payment = "Udhaar"; bill.Customer = udhaarCustomers[rnd.Next(udhaarCustomers.Length)]; }
                else if (pay < 20) { bill.Payment = "JazzCash"; }

                bill.Subtotal = bill.Lines.Sum(l => l.Total);
                bill.Discount = bill.Subtotal > 3000 && rnd.Next(3) == 0 ? 50 : 0;
                bill.Amount = bill.Subtotal - bill.Discount;
                bill.Items = (int)bill.Lines.Sum(l => l.Qty);
                bill.Profit = bill.Lines.Sum(l => (l.Price - l.Cost) * l.Qty) - bill.Discount;
                Bills.Add(bill);
            }
        }
    }

    // Report periods
    public static readonly string[] Periods = { "Today", "Week", "Month" };

    public static DateTime PeriodStart(string period) => period switch
    {
        "Week" => DateTime.Today.AddDays(-6),
        "Month" => DateTime.Today.AddDays(-29),
        _ => DateTime.Today
    };

    public static IEnumerable<PBill> BillsIn(string period) => Bills.Where(b => b.Time >= PeriodStart(period));
    public static IEnumerable<PEntry> ExpensesIn(string period) => Expenses.Where(e => e.Time >= PeriodStart(period));

    // Cash in hand
    public static decimal OpeningCash { get; set; } = 5000;
    public static List<PEntry> CashOut { get; } = new()
    {
        new() { Title = "Paid to City Wholesale", Amount = 2000, Time = DateTime.Today.AddHours(12) },
    };
    public static decimal CashSales => Bills.Where(b => b.Payment == "Cash" && b.Time.Date == DateTime.Today).Sum(b => b.Amount);
    public static decimal CashReceived { get; set; } = 1500; // udhaar payments received in cash
    public static decimal ExpectedCash => OpeningCash + CashSales + CashReceived - CashOut.Sum(c => c.Amount);

    // Petty cash
    public static List<PEntry> Petty { get; } = new()
    {
        new() { Title = "Top-up from main cash", Amount = 3000, Time = DateTime.Today.AddHours(9) },
        new() { Title = "Tea for staff", Amount = -250, Time = DateTime.Today.AddHours(11) },
        new() { Title = "Rickshaw fare", Amount = -300, Time = DateTime.Today.AddHours(14) },
    };
    public static decimal PettyBalance => Petty.Sum(p => p.Amount);

    public static List<PAccount> Accounts { get; } = new()
    {
        new() { Name = "HBL Current", Kind = "Bank", Number = "****1234", Balance = 245000 },
        new() { Name = "Meezan Bank", Kind = "Bank", Number = "****5678", Balance = 88000 },
        new() { Name = "JazzCash", Kind = "Wallet", Number = "0300-0000000", Balance = 12500 },
        new() { Name = "Easypaisa", Kind = "Wallet", Number = "0345-0000000", Balance = 7300 },
    };

    public static List<PEmployee> Employees { get; } = new()
    {
        new() { Name = "Ali", Role = "Cashier", Phone = "0300-1111111" },
        new() { Name = "Usman", Role = "Helper", Phone = "0300-2222222" },
    };

    public static List<PPurchase> Purchases { get; } = new()
    {
        new() { No = "P-0012", Supplier = "City Wholesale", Product = "Sugar 1kg", Qty = 50, Amount = 7250, Date = DateTime.Today.AddDays(-3) },
        new() { No = "P-0013", Supplier = "Fresh Dairy Co.", Product = "Milk Pack 1L", Qty = 60, Amount = 15300, Date = DateTime.Today.AddDays(-1) },
    };

    private static int _purchaseNo = 13;

    public static string NextBillNo() => $"A1-{++_billNo:0000}";
    public static string NextPurchaseNo() => $"P-{++_purchaseNo:0000}";

    public static decimal TodaySales => Bills.Where(b => b.Time.Date == DateTime.Today).Sum(b => b.Amount);
    public static decimal TodayProfit => Bills.Where(b => b.Time.Date == DateTime.Today).Sum(b => b.Profit);
    public static int TodayBills => Bills.Count(b => b.Time.Date == DateTime.Today);

    public static string Rs(decimal v) => (v < 0 ? "-Rs " : "Rs ") + Math.Abs(v).ToString("N0");

    public static decimal ParseMoney(string? text)
    {
        return decimal.TryParse((text ?? "").Replace(",", "").Trim(), out var v) ? v : 0;
    }
}
