using Shop.App.Data;
using Shop.App.UI;
using Shop.Core.Models;
using static Shop.App.Data.ShopService;

namespace Shop.App.Pages;

public class ReportsPage : BasePage
{
    private string _period = "Today";

    public ReportsPage() : base("Reports") { }

    protected override void Build()
    {
        Add(Ui.H1("Reports"));
        Add(InvoicesPage.Chips(Periods, _period, p => { _period = p; Stack.Children.Clear(); Build(); }));

        var from = PeriodStart(_period);
        var sales = Sales(from);
        var expenses = Expenses(from).Sum(e => e.Amount);
        var profit = sales.Sum(s => s.Profit);
        Add(Ui.Tiles(
            Ui.Stat("Sales", Rs(sales.Sum(s => s.Total))),
            Ui.Stat("Gross profit", Rs(profit)),
            Ui.Stat("Bills", sales.Count.ToString()),
            Ui.Stat("Expenses", Rs(expenses))));
        Add(Ui.Card(new Label { Text = $"Net profit: {Rs(profit - expenses)}", FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Colors.White }, Ui.Brand, 14));

        int days = _period == "Month" ? 14 : 7;
        Add(Ui.H2($"Daily sales (last {days} days)"));
        var recent = Sales(DateTime.Today.AddDays(-days + 1));
        var daily = Enumerable.Range(0, days).Select(i => DateTime.Today.AddDays(i - days + 1))
            .Select(d => (Day: d, Total: recent.Where(s => s.SaleDate.Date == d).Sum(s => s.Total))).ToList();
        var max = Math.Max(1, daily.Max(d => d.Total));
        var chart = new Grid { HeightRequest = 170, ColumnSpacing = days > 7 ? 4 : 10 };
        for (int i = 0; i < daily.Count; i++)
        {
            chart.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var col = new VerticalStackLayout { VerticalOptions = LayoutOptions.End, Spacing = 4 };
            col.Add(new Label { Text = daily[i].Total >= 1000 ? (daily[i].Total / 1000).ToString("0.#") + "k" : daily[i].Total.ToString("0"), FontSize = 9, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center });
            col.Add(new BoxView { HeightRequest = Math.Max(2, (double)(daily[i].Total / max) * 120), Color = i == daily.Count - 1 ? Ui.Brand : Color.FromArgb("#9CC9B6"), CornerRadius = new CornerRadius(3, 3, 0, 0) });
            col.Add(new Label { Text = days > 7 ? daily[i].Day.ToString("dd") : daily[i].Day.ToString("ddd"), FontSize = 10, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center });
            chart.Add(col, i, 0);
        }
        Add(Ui.Card(chart));

        Add(Ui.H2("Open a report"));
        foreach (var r in ReportViewPage.Names)
        {
            var name = r;
            Add(Ui.Row(new RowData(name, ReportViewPage.Describe(name), "›"), () => Go(new ReportViewPage(name, _period))));
        }
    }
}

/// <summary>Shows the report's data on screen first; export buttons are at the bottom.</summary>
public class ReportViewPage : BasePage
{
    public static readonly string[] Names =
    {
        "Sales report", "Sales tax register", "Profit report", "Product sales", "Stock report",
        "Udhaar report", "Supplier balances", "Purchases", "Expense report", "Returns", "Cash book", "Bank statement"
    };

    public static string Describe(string name) => name switch
    {
        "Sales report" => "Every invoice with payment type",
        "Sales tax register" => "Value excl. tax and sales tax per invoice",
        "Profit report" => "Sales, cost and profit per day",
        "Product sales" => "Best-selling products",
        "Stock report" => "Quantity and value of stock",
        "Udhaar report" => "Who owes how much",
        "Supplier balances" => "What we owe each supplier",
        "Purchases" => "Stock bought from suppliers",
        "Expense report" => "All expenses",
        "Returns" => "Items returned by customers",
        "Cash book" => "Today's cash in and out",
        "Bank statement" => "Bank and wallet balances",
        _ => ""
    };

    private static bool UsesPeriod(string name) =>
        name is "Sales report" or "Sales tax register" or "Profit report" or "Product sales" or "Purchases" or "Expense report" or "Returns";

    private readonly string _name;
    private string _period;

    public ReportViewPage(string name, string period) : base(name)
    {
        _name = name;
        _period = period;
    }

    protected override void Build()
    {
        Add(Ui.H1(_name));
        if (UsesPeriod(_name))
            Add(InvoicesPage.Chips(Periods, _period, p => { _period = p; Stack.Children.Clear(); Build(); }));
        else
            Add(Ui.Small($"As of {DateTime.Now:d MMM yyyy, h:mm tt}"));

        var from = PeriodStart(_period);
        var table = new VerticalStackLayout { Spacing = 8 };
        var summary = new List<View>();
        void Head(string a, string b, string c, string d) => table.Add(InvoicePage.TableRow(a, b, c, d, header: true));
        void Row(string a, string b, string c, string d) => table.Add(InvoicePage.TableRow(a, b, c, d));

        switch (_name)
        {
            case "Sales report":
            {
                var bills = Sales(from);
                foreach (var pay in bills.GroupBy(b => b.PaymentLabel))
                    summary.Add(Ui.Stat(pay.Key, Rs(pay.Sum(b => b.Total))));
                summary.Add(Ui.Stat("Total", Rs(bills.Sum(b => b.Total))));
                Head("Invoice", "Payment", "Discount", "Amount");
                foreach (var b in bills.Take(300))
                    Row($"{b.InvoiceNo}\n{b.SaleDate:d MMM h:mm tt}", b.PaymentLabel, b.Discount.ToString("N0"), b.Total.ToString("N0"));
                break;
            }
            case "Sales tax register":
            {
                var bills = Sales(from);
                summary.Add(Ui.Stat("Value excl. tax", Rs(bills.Sum(b => b.ValueExclTax))));
                summary.Add(Ui.Stat("Sales tax", Rs(bills.Sum(b => b.SalesTax))));
                summary.Add(Ui.Stat("Total incl. tax", Rs(bills.Sum(b => b.Total))));
                summary.Add(Ui.Stat("Invoices", bills.Count.ToString()));
                Head("Invoice / FBR no.", "", "Excl. tax", "Tax");
                foreach (var b in bills.Take(300))
                {
                    var label = $"{b.InvoiceNo} · {b.SaleDate:d MMM}" + (string.IsNullOrEmpty(b.FbrInvoiceNo) ? "" : $"\n{b.FbrInvoiceNo}");
                    Row(label, "", b.ValueExclTax.ToString("N0"), b.SalesTax.ToString("N0"));
                }
                break;
            }
            case "Profit report":
            {
                var bills = Sales(from);
                var total = bills.Sum(b => b.Total);
                var profit = bills.Sum(b => b.Profit);
                summary.Add(Ui.Stat("Sales", Rs(total)));
                summary.Add(Ui.Stat("Cost", Rs(total - profit)));
                summary.Add(Ui.Stat("Gross profit", Rs(profit)));
                summary.Add(Ui.Stat("Margin", total == 0 ? "0%" : (profit / total).ToString("P0")));
                Head("Day", "Bills", "Sales", "Profit");
                foreach (var d in bills.GroupBy(b => b.SaleDate.Date).OrderByDescending(g => g.Key))
                    Row(d.Key.ToString("ddd d MMM"), d.Count().ToString(), d.Sum(b => b.Total).ToString("N0"), d.Sum(b => b.Profit).ToString("N0"));
                break;
            }
            case "Product sales":
            {
                var lines = Sales(from, withItems: true).SelectMany(b => b.Items).GroupBy(l => l.ProductName)
                    .Select(g => (Name: g.Key, Qty: g.Sum(l => l.Quantity), Sales: g.Sum(l => l.LineTotal - l.Discount), Profit: g.Sum(l => l.LineTotal - l.Discount - l.CostPrice * l.Quantity)))
                    .OrderByDescending(x => x.Sales).ToList();
                summary.Add(Ui.Stat("Products sold", lines.Count.ToString()));
                summary.Add(Ui.Stat("Units sold", lines.Sum(x => x.Qty).ToString("N0")));
                Head("Product", "Qty", "Sales", "Profit");
                foreach (var x in lines)
                    Row(x.Name, x.Qty.ToString("0.##"), x.Sales.ToString("N0"), x.Profit.ToString("N0"));
                break;
            }
            case "Stock report":
            {
                var products = Products();
                summary.Add(Ui.Stat("Stock value (cost)", Rs(products.Sum(p => p.Stock * p.Product.CostPrice))));
                summary.Add(Ui.Stat("Low stock items", products.Count(p => p.IsLow).ToString()));
                Head("Product", "Qty", "Cost", "Value");
                foreach (var p in products)
                    Row(p.IsLow ? $"{p.Product.Name} (low)" : p.Product.Name, p.Stock.ToString("0.##"), p.Product.CostPrice.ToString("N0"), (p.Stock * p.Product.CostPrice).ToString("N0"));
                break;
            }
            case "Udhaar report":
            {
                var rows = Customers().Where(c => c.Balance != 0).OrderByDescending(c => c.Balance).ToList();
                summary.Add(Ui.Stat("Total to receive", Rs(rows.Sum(c => Math.Max(0, c.Balance)))));
                summary.Add(Ui.Stat("Customers", rows.Count(c => c.Balance > 0).ToString()));
                Head("Customer", "", "Phone", "Balance");
                foreach (var c in rows)
                    Row(c.Customer.Name, "", c.Customer.Phone ?? "", c.Balance.ToString("N0"));
                break;
            }
            case "Supplier balances":
            {
                var rows = Suppliers().OrderByDescending(s => s.Balance).ToList();
                summary.Add(Ui.Stat("Total we owe", Rs(rows.Sum(s => Math.Max(0, s.Balance)))));
                Head("Supplier", "", "Phone", "Balance");
                foreach (var s in rows)
                    Row(s.Supplier.Name, "", s.Supplier.Phone ?? "", s.Balance.ToString("N0"));
                break;
            }
            case "Purchases":
            {
                var list = Purchases().Where(p => p.Date >= from).ToList();
                summary.Add(Ui.Stat("Total purchases", Rs(list.Sum(p => p.Amount))));
                summary.Add(Ui.Stat("On credit", Rs(list.Where(p => p.PaidFromAccountId == null).Sum(p => p.Amount))));
                Head("Purchase", "Qty", "Rate", "Amount");
                foreach (var p in list)
                    Row($"{p.PurchaseNo} · {p.Date:d MMM}\n{p.SupplierName} – {p.ProductName}", p.Quantity.ToString("0.##"), p.UnitCost.ToString("N0"), p.Amount.ToString("N0"));
                break;
            }
            case "Expense report":
            {
                var list = Expenses(from);
                summary.Add(Ui.Stat("Total expenses", Rs(list.Sum(e => e.Amount))));
                summary.Add(Ui.Stat("Entries", list.Count.ToString()));
                Head("Expense", "", "Date", "Amount");
                foreach (var e in list)
                    Row(e.Title, "", e.Date.ToString("d MMM"), e.Amount.ToString("N0"));
                break;
            }
            case "Returns":
            {
                var list = ShopService.Returns(from);
                summary.Add(Ui.Stat("Returned value", Rs(list.Sum(r => r.Amount))));
                summary.Add(Ui.Stat("Returns", list.Count.ToString()));
                Head("Item", "Qty", "Refund", "Amount");
                foreach (var r in list)
                    Row($"{r.ProductName}\n{r.InvoiceNo} · {r.Date:d MMM}", r.Quantity.ToString("0.##"), r.Refund, r.Amount.ToString("N0"));
                break;
            }
            case "Cash book":
            {
                var cash = CashAccount();
                var today = Entries(cash.Account.Id, DateTime.Today);
                var opening = cash.Balance - today.Sum(e => e.Amount);
                summary.Add(Ui.Stat("Opening", Rs(opening)));
                summary.Add(Ui.Stat("Closing", Rs(cash.Balance)));
                Head("Entry", "Time", "In", "Out");
                foreach (var e in today)
                    Row(e.Title, e.Date.ToString("h:mm tt"), e.Amount > 0 ? e.Amount.ToString("N0") : "", e.Amount < 0 ? (-e.Amount).ToString("N0") : "");
                break;
            }
            case "Bank statement":
            {
                var banks = BankAccounts();
                summary.Add(Ui.Stat("Banks", Rs(banks.Where(a => a.Account.Kind == AccountKinds.Bank).Sum(a => a.Balance))));
                summary.Add(Ui.Stat("Wallets", Rs(banks.Where(a => a.Account.Kind == AccountKinds.Wallet).Sum(a => a.Balance))));
                Head("Account", "", "Type", "Balance");
                foreach (var a in banks)
                    Row($"{a.Account.Name}\n{a.Account.Number}", "", a.Account.Kind, a.Balance.ToString("N0"));
                break;
            }
        }

        if (summary.Count > 0) Add(Ui.Tiles(summary.ToArray()));
        if (table.Children.Count <= 1) table.Add(Ui.Small("No data for this period."));
        Add(Ui.Card(table));
        Add(Ui.TwoCol(
            Ui.Secondary("Export Excel", async (_, _) => await Info("Excel export is added in step 3 (printing and export).")),
            Ui.Primary("Export PDF", async (_, _) => await Info("PDF export is added in step 3 (printing and export)."))));
    }
}
