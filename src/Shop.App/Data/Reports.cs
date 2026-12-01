using Shop.Core.Models;
using static Shop.App.Data.ShopService;

namespace Shop.App.Data;

/// <summary>A report as data, so the screen, PDF and Excel all show exactly the same thing.</summary>
public record ReportData(
    string Title,
    string Subtitle,
    List<(string Label, string Value)> Summary,
    string[] Columns,
    List<string[]> Rows);

public static class Reports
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

    public static bool UsesPeriod(string name) =>
        name is "Sales report" or "Sales tax register" or "Profit report" or "Product sales" or "Purchases" or "Expense report" or "Returns";

    private static string PeriodText(string period) => period switch
    {
        "Week" => $"Last 7 days ({PeriodStart(period):d MMM} – {DateTime.Today:d MMM yyyy})",
        "Month" => $"Last 30 days ({PeriodStart(period):d MMM} – {DateTime.Today:d MMM yyyy})",
        _ => $"Today ({DateTime.Today:d MMM yyyy})"
    };

    private static string M(decimal v) => v.ToString("N0");

    public static ReportData Build(string name, string period)
    {
        var from = PeriodStart(period);
        var subtitle = UsesPeriod(name) ? PeriodText(period) : $"As of {DateTime.Now:d MMM yyyy, h:mm tt}";
        var summary = new List<(string, string)>();
        var rows = new List<string[]>();
        string[] cols;

        switch (name)
        {
            case "Sales report":
            {
                var bills = Sales(from);
                foreach (var pay in bills.GroupBy(b => b.PaymentLabel))
                    summary.Add((pay.Key, Rs(pay.Sum(b => b.Total))));
                summary.Add(("Total", Rs(bills.Sum(b => b.Total))));
                cols = new[] { "Invoice", "Payment", "Discount", "Amount" };
                foreach (var b in bills)
                    rows.Add(new[] { $"{b.InvoiceNo}\n{b.SaleDate:d MMM h:mm tt}", b.PaymentLabel, M(b.Discount), M(b.Total) });
                break;
            }
            case "Sales tax register":
            {
                var bills = Sales(from);
                summary.Add(("Value excl. tax", Rs(bills.Sum(b => b.ValueExclTax))));
                summary.Add(("Sales tax", Rs(bills.Sum(b => b.SalesTax))));
                summary.Add(("Total incl. tax", Rs(bills.Sum(b => b.Total))));
                summary.Add(("Invoices", bills.Count.ToString()));
                cols = new[] { "Invoice / FBR no.", "Date", "Excl. tax", "Tax" };
                foreach (var b in bills)
                    rows.Add(new[] { b.InvoiceNo + (string.IsNullOrEmpty(b.FbrInvoiceNo) ? "" : $"\n{b.FbrInvoiceNo}"), b.SaleDate.ToString("d MMM"), M(b.ValueExclTax), M(b.SalesTax) });
                break;
            }
            case "Profit report":
            {
                var bills = Sales(from);
                var total = bills.Sum(b => b.Total);
                var profit = bills.Sum(b => b.Profit);
                summary.Add(("Sales", Rs(total)));
                summary.Add(("Cost", Rs(total - profit)));
                summary.Add(("Gross profit", Rs(profit)));
                summary.Add(("Margin", total == 0 ? "0%" : (profit / total).ToString("P0")));
                cols = new[] { "Day", "Bills", "Sales", "Profit" };
                foreach (var d in bills.GroupBy(b => b.SaleDate.Date).OrderByDescending(g => g.Key))
                    rows.Add(new[] { d.Key.ToString("ddd d MMM"), d.Count().ToString(), M(d.Sum(b => b.Total)), M(d.Sum(b => b.Profit)) });
                break;
            }
            case "Product sales":
            {
                var lines = Sales(from, withItems: true).SelectMany(b => b.Items).GroupBy(l => l.ProductName)
                    .Select(g => (Name: g.Key, Qty: g.Sum(l => l.Quantity), Sales: g.Sum(l => l.LineTotal - l.Discount), Profit: g.Sum(l => l.LineTotal - l.Discount - l.CostPrice * l.Quantity)))
                    .OrderByDescending(x => x.Sales).ToList();
                summary.Add(("Products sold", lines.Count.ToString()));
                summary.Add(("Units sold", lines.Sum(x => x.Qty).ToString("N0")));
                cols = new[] { "Product", "Qty", "Sales", "Profit" };
                foreach (var x in lines)
                    rows.Add(new[] { x.Name, x.Qty.ToString("0.##"), M(x.Sales), M(x.Profit) });
                break;
            }
            case "Stock report":
            {
                var products = Products();
                summary.Add(("Stock value (cost)", Rs(products.Sum(p => p.Stock * p.Product.CostPrice))));
                summary.Add(("Low stock items", products.Count(p => p.IsLow).ToString()));
                cols = new[] { "Product", "Qty", "Cost", "Value" };
                foreach (var p in products)
                    rows.Add(new[] { p.IsLow ? $"{p.Product.Name} (low)" : p.Product.Name, p.Stock.ToString("0.##"), M(p.Product.CostPrice), M(p.Stock * p.Product.CostPrice) });
                break;
            }
            case "Udhaar report":
            {
                var list = Customers().Where(c => c.Balance != 0).OrderByDescending(c => c.Balance).ToList();
                summary.Add(("Total to receive", Rs(list.Sum(c => Math.Max(0, c.Balance)))));
                summary.Add(("Customers", list.Count(c => c.Balance > 0).ToString()));
                cols = new[] { "Customer", "Phone", "", "Balance" };
                foreach (var c in list)
                    rows.Add(new[] { c.Customer.Name, c.Customer.Phone ?? "", "", M(c.Balance) });
                break;
            }
            case "Supplier balances":
            {
                var list = Suppliers().OrderByDescending(s => s.Balance).ToList();
                summary.Add(("Total we owe", Rs(list.Sum(s => Math.Max(0, s.Balance)))));
                cols = new[] { "Supplier", "Phone", "", "Balance" };
                foreach (var s in list)
                    rows.Add(new[] { s.Supplier.Name, s.Supplier.Phone ?? "", "", M(s.Balance) });
                break;
            }
            case "Purchases":
            {
                var list = Purchases().Where(p => p.Date >= from).ToList();
                summary.Add(("Total purchases", Rs(list.Sum(p => p.Amount))));
                summary.Add(("On credit", Rs(list.Where(p => p.PaidFromAccountId == null).Sum(p => p.Amount))));
                cols = new[] { "Purchase", "Qty", "Rate", "Amount" };
                foreach (var p in list)
                    rows.Add(new[] { $"{p.PurchaseNo} · {p.Date:d MMM}\n{p.SupplierName} – {p.ProductName}", p.Quantity.ToString("0.##"), M(p.UnitCost), M(p.Amount) });
                break;
            }
            case "Expense report":
            {
                var list = Expenses(from);
                summary.Add(("Total expenses", Rs(list.Sum(e => e.Amount))));
                summary.Add(("Entries", list.Count.ToString()));
                cols = new[] { "Expense", "Date", "", "Amount" };
                foreach (var e in list)
                    rows.Add(new[] { e.Title, e.Date.ToString("d MMM"), "", M(e.Amount) });
                break;
            }
            case "Returns":
            {
                var list = ShopService.Returns(from);
                summary.Add(("Returned value", Rs(list.Sum(r => r.Amount))));
                summary.Add(("Returns", list.Count.ToString()));
                cols = new[] { "Item", "Qty", "Refund", "Amount" };
                foreach (var r in list)
                    rows.Add(new[] { $"{r.ProductName}\n{r.InvoiceNo} · {r.Date:d MMM}", r.Quantity.ToString("0.##"), r.Refund, M(r.Amount) });
                break;
            }
            case "Cash book":
            {
                var cash = CashAccount();
                var today = Entries(cash.Account.Id, DateTime.Today);
                summary.Add(("Opening", Rs(cash.Balance - today.Sum(e => e.Amount))));
                summary.Add(("Closing", Rs(cash.Balance)));
                cols = new[] { "Entry", "Time", "In", "Out" };
                foreach (var e in today)
                    rows.Add(new[] { e.Title, e.Date.ToString("h:mm tt"), e.Amount > 0 ? M(e.Amount) : "", e.Amount < 0 ? M(-e.Amount) : "" });
                break;
            }
            case "Bank statement":
            {
                var banks = BankAccounts();
                summary.Add(("Banks", Rs(banks.Where(a => a.Account.Kind == AccountKinds.Bank).Sum(a => a.Balance))));
                summary.Add(("Wallets", Rs(banks.Where(a => a.Account.Kind == AccountKinds.Wallet).Sum(a => a.Balance))));
                cols = new[] { "Account", "Number", "Type", "Balance" };
                foreach (var a in banks)
                    rows.Add(new[] { a.Account.Name, a.Account.Number ?? "", a.Account.Kind, M(a.Balance) });
                break;
            }
            default:
                cols = new[] { "", "", "", "" };
                break;
        }

        return new ReportData(name, subtitle, summary, cols, rows);
    }
}
