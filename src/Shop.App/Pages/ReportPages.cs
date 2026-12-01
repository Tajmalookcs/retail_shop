using Shop.App.Preview;

namespace Shop.App.Pages;

public class ReportsPage : BasePage
{
    private string _period = "Today";

    public ReportsPage() : base("Reports") { }

    protected override void Build()
    {
        Add(Ui.H1("Reports"));
        Add(InvoicesPage.Chips(Store.Periods, _period, p => { _period = p; Stack.Children.Clear(); Build(); }));

        var bills = Store.BillsIn(_period).ToList();
        var expenses = Store.ExpensesIn(_period).Sum(e => e.Amount);
        var profit = bills.Sum(b => b.Profit);
        Add(Ui.Tiles(
            Ui.Stat("Sales", Store.Rs(bills.Sum(b => b.Amount))),
            Ui.Stat("Gross profit", Store.Rs(profit)),
            Ui.Stat("Bills", bills.Count.ToString()),
            Ui.Stat("Expenses", Store.Rs(expenses))));
        Add(Ui.Card(new Label { Text = $"Net profit: {Store.Rs(profit - expenses)}", FontSize = 17, FontAttributes = FontAttributes.Bold, TextColor = Colors.White }, Ui.Brand, 14));

        // Daily sales chart from demo data
        int days = _period == "Month" ? 14 : 7;
        Add(Ui.H2($"Daily sales (last {days} days)"));
        var daily = Enumerable.Range(0, days).Select(i => DateTime.Today.AddDays(i - days + 1))
            .Select(d => (Day: d, Total: Store.Bills.Where(b => b.Time.Date == d).Sum(b => b.Amount))).ToList();
        var max = Math.Max(1, daily.Max(d => d.Total));
        var chart = new Grid { HeightRequest = 170, ColumnSpacing = days > 7 ? 4 : 10 };
        for (int i = 0; i < daily.Count; i++)
        {
            chart.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
            var col = new VerticalStackLayout { VerticalOptions = LayoutOptions.End, Spacing = 4 };
            col.Add(new Label { Text = (daily[i].Total / 1000).ToString("0") + "k", FontSize = 9, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center });
            col.Add(new BoxView { HeightRequest = (double)(daily[i].Total / max) * 120, Color = i == daily.Count - 1 ? Ui.Brand : Color.FromArgb("#9CC9B6"), CornerRadius = new CornerRadius(3, 3, 0, 0) });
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
        Add(Ui.PreviewNote());
    }
}

/// <summary>Shows the report's data on screen first; export buttons are at the bottom.</summary>
public class ReportViewPage : BasePage
{
    public static readonly string[] Names =
    {
        "Sales report", "Sales tax register", "Profit report", "Product sales", "Stock report",
        "Udhaar report", "Expense report", "Cash book", "Bank statement"
    };

    public static string Describe(string name) => name switch
    {
        "Sales report" => "Every invoice with payment type",
        "Sales tax register" => "Value excl. tax, sales tax and FBR number per invoice",
        "Profit report" => "Sales, cost and profit per day",
        "Product sales" => "Best-selling products",
        "Stock report" => "Quantity and value of stock",
        "Udhaar report" => "Who owes how much",
        "Expense report" => "All expenses",
        "Cash book" => "Today's cash in and out",
        "Bank statement" => "Bank and wallet balances",
        _ => ""
    };

    private static bool UsesPeriod(string name) => name is "Sales report" or "Sales tax register" or "Profit report" or "Product sales" or "Expense report";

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
            Add(InvoicesPage.Chips(Store.Periods, _period, p => { _period = p; Stack.Children.Clear(); Build(); }));
        else
            Add(Ui.Small($"As of {DateTime.Now:d MMM yyyy, h:mm tt}"));

        var table = new VerticalStackLayout { Spacing = 8 };
        var summary = new List<View>();

        switch (_name)
        {
            case "Sales report":
            {
                var bills = Store.BillsIn(_period).OrderByDescending(b => b.Time).ToList();
                foreach (var pay in bills.GroupBy(b => b.Payment))
                    summary.Add(Ui.Stat(pay.Key, Store.Rs(pay.Sum(b => b.Amount))));
                summary.Add(Ui.Stat("Total", Store.Rs(bills.Sum(b => b.Amount))));
                table.Add(InvoicePage.TableRow("Invoice", "Items", "Payment", "Amount", header: true));
                foreach (var b in bills.Take(150))
                    table.Add(InvoicePage.TableRow($"{b.No}\n{b.Time:d MMM h:mm tt}", b.Items.ToString(), b.Payment, b.Amount.ToString("N0")));
                break;
            }
            case "Sales tax register":
            {
                var bills = Store.BillsIn(_period).OrderByDescending(b => b.Time).ToList();
                summary.Add(Ui.Stat("Value excl. tax", Store.Rs(bills.Sum(b => b.ValueExclTax))));
                summary.Add(Ui.Stat("Sales tax", Store.Rs(bills.Sum(b => b.SalesTax))));
                summary.Add(Ui.Stat("Total incl. tax", Store.Rs(bills.Sum(b => b.Amount))));
                summary.Add(Ui.Stat("Invoices", bills.Count.ToString()));
                table.Add(InvoicePage.TableRow("Invoice / FBR no.", "", "Excl. tax", "Tax", header: true));
                foreach (var b in bills.Take(150))
                {
                    var label = Store.FbrOn ? $"{b.No} · {b.Time:d MMM}\n{b.FbrInvoiceNo}" : $"{b.No} · {b.Time:d MMM}";
                    table.Add(InvoicePage.TableRow(label, "", b.ValueExclTax.ToString("N0"), b.SalesTax.ToString("N0")));
                }
                break;
            }
            case "Profit report":
            {
                var bills = Store.BillsIn(_period).ToList();
                var sales = bills.Sum(b => b.Amount);
                var profit = bills.Sum(b => b.Profit);
                summary.Add(Ui.Stat("Sales", Store.Rs(sales)));
                summary.Add(Ui.Stat("Cost", Store.Rs(sales - profit)));
                summary.Add(Ui.Stat("Gross profit", Store.Rs(profit)));
                summary.Add(Ui.Stat("Margin", sales == 0 ? "0%" : (profit / sales).ToString("P0")));
                table.Add(InvoicePage.TableRow("Day", "Bills", "Sales", "Profit", header: true));
                foreach (var d in bills.GroupBy(b => b.Time.Date).OrderByDescending(g => g.Key))
                    table.Add(InvoicePage.TableRow(d.Key.ToString("ddd d MMM"), d.Count().ToString(), d.Sum(b => b.Amount).ToString("N0"), d.Sum(b => b.Profit).ToString("N0")));
                break;
            }
            case "Product sales":
            {
                var lines = Store.BillsIn(_period).SelectMany(b => b.Lines).GroupBy(l => l.Product)
                    .Select(g => (Name: g.Key, Qty: g.Sum(l => l.Qty), Sales: g.Sum(l => l.Total), Profit: g.Sum(l => (l.Price - l.Cost) * l.Qty)))
                    .OrderByDescending(x => x.Sales).ToList();
                summary.Add(Ui.Stat("Products sold", lines.Count.ToString()));
                summary.Add(Ui.Stat("Units sold", lines.Sum(x => x.Qty).ToString("N0")));
                table.Add(InvoicePage.TableRow("Product", "Qty", "Sales", "Profit", header: true));
                foreach (var x in lines)
                    table.Add(InvoicePage.TableRow(x.Name, x.Qty.ToString("0"), x.Sales.ToString("N0"), x.Profit.ToString("N0")));
                break;
            }
            case "Stock report":
            {
                summary.Add(Ui.Stat("Stock value (cost)", Store.Rs(Store.Products.Sum(p => p.Stock * p.Cost))));
                summary.Add(Ui.Stat("Low stock items", Store.Products.Count(p => p.IsLow).ToString()));
                table.Add(InvoicePage.TableRow("Product", "Qty", "Cost", "Value", header: true));
                foreach (var p in Store.Products.OrderBy(p => p.Name))
                    table.Add(InvoicePage.TableRow(p.IsLow ? $"{p.Name} (low)" : p.Name, p.Stock.ToString("0"), p.Cost.ToString("N0"), (p.Stock * p.Cost).ToString("N0")));
                break;
            }
            case "Udhaar report":
            {
                summary.Add(Ui.Stat("Total to receive", Store.Rs(Store.Customers.Sum(c => c.Udhaar))));
                summary.Add(Ui.Stat("Customers", Store.Customers.Count(c => c.Udhaar > 0).ToString()));
                table.Add(InvoicePage.TableRow("Customer", "Bills", "Phone", "Balance", header: true));
                foreach (var c in Store.Customers.OrderByDescending(c => c.Udhaar))
                    table.Add(InvoicePage.TableRow(c.Name, Store.Bills.Count(b => b.Customer == c.Name).ToString(), c.Phone, c.Udhaar.ToString("N0")));
                break;
            }
            case "Expense report":
            {
                var list = Store.ExpensesIn(_period).OrderByDescending(e => e.Time).ToList();
                summary.Add(Ui.Stat("Total expenses", Store.Rs(list.Sum(e => e.Amount))));
                summary.Add(Ui.Stat("Entries", list.Count.ToString()));
                table.Add(InvoicePage.TableRow("Expense", "", "Date", "Amount", header: true));
                foreach (var e in list)
                    table.Add(InvoicePage.TableRow(e.Title, "", e.Time.ToString("d MMM"), e.Amount.ToString("N0")));
                break;
            }
            case "Cash book":
            {
                summary.Add(Ui.Stat("Expected cash", Store.Rs(Store.ExpectedCash)));
                summary.Add(Ui.Stat("Petty cash", Store.Rs(Store.PettyBalance)));
                table.Add(InvoicePage.TableRow("Entry", "", "In", "Out", header: true));
                table.Add(InvoicePage.TableRow("Opening cash", "", Store.OpeningCash.ToString("N0"), ""));
                foreach (var b in Store.Bills.Where(b => b.Time.Date == DateTime.Today && b.Payment == "Cash").OrderBy(b => b.Time))
                    table.Add(InvoicePage.TableRow($"Sale {b.No}", "", b.Amount.ToString("N0"), ""));
                if (Store.CashReceived > 0) table.Add(InvoicePage.TableRow("Udhaar received", "", Store.CashReceived.ToString("N0"), ""));
                foreach (var c in Store.CashOut)
                    table.Add(InvoicePage.TableRow(c.Title, "", "", c.Amount.ToString("N0")));
                break;
            }
            case "Bank statement":
            {
                summary.Add(Ui.Stat("Banks", Store.Rs(Store.Accounts.Where(a => a.Kind == "Bank").Sum(a => a.Balance))));
                summary.Add(Ui.Stat("Wallets", Store.Rs(Store.Accounts.Where(a => a.Kind == "Wallet").Sum(a => a.Balance))));
                table.Add(InvoicePage.TableRow("Account", "", "Type", "Balance", header: true));
                foreach (var a in Store.Accounts)
                    table.Add(InvoicePage.TableRow($"{a.Name}\n{a.Number}", "", a.Kind, a.Balance.ToString("N0")));
                table.Add(InvoicePage.TableRow("JazzCash sales (month)", "", "Wallet", Store.BillsIn("Month").Where(b => b.Payment == "JazzCash").Sum(b => b.Amount).ToString("N0")));
                break;
            }
        }

        Add(Ui.Tiles(summary.ToArray()));
        Add(Ui.Card(table));
        Add(Ui.TwoCol(
            Ui.Secondary("Export Excel", async (_, _) => await Info($"{_name} would be saved as an Excel file. (Preview)")),
            Ui.Primary("Export PDF", async (_, _) => await Info($"{_name} would be saved as a PDF to share or print. (Preview)"))));
        Add(Ui.PreviewNote());
    }
}
