using Shop.App.Data;
using Shop.App.UI;
using static Shop.App.Data.ShopService;

namespace Shop.App.Pages;

/// <summary>Dashboard (Spatial UI): greeting, cyan "New sale", frosted stat cards, recent bills, low stock.</summary>
public class DashboardPage : BasePage
{
    // The title is the business name (the side menu has no "Dashboard" item; the logo opens this page).
    public DashboardPage() : base(AppSettings.ShopName) { }

    // Top bar shows only the shop name here.
    protected override string BarTitle => "";

    // Bills, stock and cash from the shop's other devices show up as soon as they arrive.
    protected override bool RefreshAfterSync(bool dataArrived) => dataArrived;

    protected override void Build()
    {
        Title = AppSettings.ShopName;

        // Greeting
        var hour = DateTime.Now.Hour;
        var part = hour < 12 ? "Good morning" : hour < 17 ? "Good afternoon" : "Good evening";
        var first = Auth.CurrentName.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        var hello = new Label
        {
            Text = first.Length > 0 ? $"{part}, {first}." : $"{part}.",
            FontFamily = Ui.FontStrong, FontSize = Ui.IsDesktop ? 34 : 28, TextColor = Ui.Ink,
            LineBreakMode = LineBreakMode.WordWrap, Margin = new Thickness(4, 8, 0, 0)
        };
        Add(hello);
        var sub = Ui.Small($"{DateTime.Now:dddd, d MMMM} · today's sales, cash and stock at a glance.");
        sub.FontSize = 13;
        sub.Margin = new Thickness(4, 0, 0, 4);
        Add(sub);
        var newSale = Ui.Pill("+  New sale", async (_, _) => await ((AppShell)Shell.Current).OpenAsync("sale"));
        newSale.Margin = new Thickness(4, 0, 0, 6);
        Add(newSale);

        var products = Products(activeOnly: true);
        if (products.Count == 0)
        {
            Add(Ui.Card(new VerticalStackLayout
            {
                Spacing = 6,
                Children =
                {
                    Ui.H2("Welcome! Let's set up your shop"),
                    Ui.Small("1. Settings: choose your receipt printer and counter setup."),
                    Ui.Small("2. Products: add the items you sell (or Settings → Add sample products to try the app)."),
                    Ui.Small("3. Sale (POS): start billing.")
                }
            }, null, new Thickness(18, 14)));
        }

        // Stat cards
        var today = Sales(DateTime.Today);
        var yesterday = Sales(DateTime.Today.AddDays(-1)).Where(s => s.SaleDate < DateTime.Today).ToList();
        var profit = today.Sum(s => s.Profit);
        var profitBefore = yesterday.Sum(s => s.Profit);
        string profitTrend;
        bool profitDown = false;
        if (profitBefore > 0)
        {
            var change = (profit - profitBefore) / profitBefore * 100;
            profitDown = change < 0;
            profitTrend = $"{(change >= 0 ? "+" : "")}{change:0}% vs yesterday";
        }
        else profitTrend = yesterday.Count == 0 ? "No sales yesterday" : "vs Rs 0 yesterday";

        var accounts = Accounts();
        var bank = accounts.Where(a => a.Account.Kind is "Bank" or "Wallet").Sum(a => a.Balance);
        var petty = accounts.Where(a => a.Account.Kind == "Petty").Sum(a => a.Balance);
        var owing = Customers().Where(c => c.Balance > 0).ToList();

        Add(Ui.Tiles(
            Ui.Stat("Today's sales", Rs(today.Sum(s => s.Total)), $"{today.Count} bill{(today.Count == 1 ? "" : "s")}"),
            Ui.Stat("Profit today", Rs(profit), profitTrend, profitDown),
            Ui.Stat("Cash in hand", Rs(accounts.Where(a => a.Account.Kind == "Cash").Sum(a => a.Balance)), $"Bank {Rs(bank)} · Petty {Rs(petty)}"),
            Ui.Stat("Udhaar to receive", Rs(owing.Sum(c => c.Balance)), $"{owing.Count} customer{(owing.Count == 1 ? "" : "s")}")));

        // Quick actions (outline pills)
        var quick = new FlexLayout { Wrap = Microsoft.Maui.Layouts.FlexWrap.Wrap, Margin = new Thickness(0, 2, 0, 0) };
        foreach (var (text, open) in new (string, Func<Page>)[]
                 {
                     ("Add product", () => ProductsPage.ProductForm(null)),
                     ("Stock in", () => StockPage.StockInForm()),
                     ("Add customer", () => CustomersPage.CustomerForm(null))
                 })
        {
            var make = open;
            var b = Ui.Pill(text, async (_, _) => await Go(make()), primary: false);
            b.Margin = new Thickness(0, 0, 8, 8);
            quick.Children.Add(b);
        }
        Add(quick);

        // Recent bills + low stock (side by side on the PC)
        var low = products.Where(p => p.IsLow).ToList();
        var billsCard = BillsCard(today);
        var lowCard = low.Count > 0 ? LowCard(low) : null;
        if (Ui.IsDesktop && lowCard != null)
        {
            var g = new Grid
            {
                ColumnDefinitions = { new ColumnDefinition(new GridLength(3, GridUnitType.Star)), new ColumnDefinition(new GridLength(2, GridUnitType.Star)) },
                ColumnSpacing = 12
            };
            g.Add(billsCard, 0, 0);
            g.Add(lowCard, 1, 0);
            Add(g);
        }
        else
        {
            Add(billsCard);
            if (lowCard != null) Add(lowCard);
        }
    }

    private View BillsCard(List<Shop.Core.Models.Sale> today)
    {
        var stack = new VerticalStackLayout { Spacing = 0 };
        stack.Add(CardTitle("Recent bills"));
        if (today.Count == 0)
            stack.Add(new Label { Text = "No bills yet today.", FontSize = 13, TextColor = Ui.Muted, Margin = new Thickness(8, 4, 8, 10) });
        foreach (var s in today.Take(6))
        {
            var sale = s;
            if (stack.Children.Count > 1) stack.Add(Ui.Separator());
            stack.Add(Ui.Row(new RowData(s.InvoiceNo, $"{s.PaymentLabel} · {s.CustomerName} · {s.SaleDate:h:mm tt}", Rs(s.Total))
                { Dot = Ui.PayColor(s.PaymentKind) }, () => Go(new InvoicePage(sale.Id))));
        }
        var all = new Label
        {
            Text = "All invoices ›", FontSize = 13, FontFamily = Ui.FontStrong, TextColor = Ui.Muted,
            Margin = new Thickness(8, 8, 8, 6)
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await ((AppShell)Shell.Current).OpenAsync("invoices");
        all.GestureRecognizers.Add(tap);
        stack.Add(all);
        return Ui.Card(stack, null, new Thickness(10, 8));
    }

    private View LowCard(List<ProductRow> low)
    {
        var stack = new VerticalStackLayout { Spacing = 0 };
        stack.Add(CardTitle($"Low stock ({low.Count})"));
        foreach (var p in low.Take(8))
        {
            if (stack.Children.Count > 1) stack.Add(Ui.Separator());
            stack.Add(Ui.Row(new RowData(p.Product.Name, p.Product.Category, "", $"{p.Stock:0.##} left", true)));
        }
        return Ui.Card(stack, null, new Thickness(10, 8));
    }

    private static Label CardTitle(string text) => new()
    {
        Text = text, FontFamily = Ui.FontStrong, FontSize = 16, TextColor = Ui.Ink, Margin = new Thickness(8, 6, 8, 4)
    };
}
