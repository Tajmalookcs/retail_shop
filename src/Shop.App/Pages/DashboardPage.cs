using Shop.App.Data;
using Shop.App.UI;
using static Shop.App.Data.ShopService;

namespace Shop.App.Pages;

public class DashboardPage : BasePage
{
    // The title is the business name (the side menu has no "Dashboard" item; the logo opens this page).
    public DashboardPage() : base(AppSettings.ShopName) { }

    protected override void Build()
    {
        Title = AppSettings.ShopName;
        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
        head.Add(Ui.Logo(48, onDark: false), 0, 0);
        var names = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Spacing = 2 };
        var title = Ui.H1(AppSettings.ShopName);
        title.LineBreakMode = LineBreakMode.WordWrap;
        names.Add(title);
        names.Add(Ui.Small(DateTime.Now.ToString("dddd, d MMMM yyyy")));
        head.Add(names, 1, 0);
        Add(head);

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
            }));
        }

        // Today's sales
        var today = Sales(DateTime.Today);
        var hero = new VerticalStackLayout { Spacing = 6 };
        hero.Add(new Label { Text = "Today's sales", FontSize = 13, TextColor = Ui.OnBrand });
        hero.Add(new Label { Text = Rs(today.Sum(s => s.Total)), FontSize = 30, FontAttributes = FontAttributes.Bold, TextColor = Ui.OnBrand });
        hero.Add(new Label { Text = $"{today.Count} bills · Profit {Rs(today.Sum(s => s.Profit))}", FontSize = 13, TextColor = Ui.OnBrand });
        Add(Ui.Card(hero, Ui.Brand, 18));

        var accounts = Accounts();
        Add(Ui.Tiles(
            Ui.Stat("Cash in hand", Rs(accounts.Where(a => a.Account.Kind == "Cash").Sum(a => a.Balance))),
            Ui.Stat("Bank & wallets", Rs(accounts.Where(a => a.Account.Kind is "Bank" or "Wallet").Sum(a => a.Balance))),
            Ui.Stat("Udhaar to receive", Rs(Customers().Sum(c => Math.Max(0, c.Balance)))),
            Ui.Stat("Petty cash", Rs(accounts.Where(a => a.Account.Kind == "Petty").Sum(a => a.Balance)))));

        Add(Ui.H2("Quick actions"));
        Add(Ui.Tiles(
            Ui.Primary("New sale", async (_, _) => await ((AppShell)Shell.Current).OpenAsync("sale")),
            Ui.Secondary("Add product", async (_, _) => await Go(ProductsPage.ProductForm(null))),
            Ui.Secondary("Stock in", async (_, _) => await Go(StockPage.StockInForm())),
            Ui.Secondary("Add customer", async (_, _) => await Go(CustomersPage.CustomerForm(null)))));

        var low = products.Where(p => p.IsLow).ToList();
        if (low.Count > 0)
        {
            Add(Ui.H2($"Low stock ({low.Count})"));
            foreach (var p in low.Take(8))
                Add(Ui.Row(new RowData(p.Product.Name, p.Product.Category, "", $"{p.Stock:0.##} left", true)));
        }

        if (today.Count > 0)
        {
            Add(Ui.H2("Recent bills"));
            foreach (var s in today.Take(5))
            {
                var sale = s;
                Add(Ui.Row(new RowData(s.InvoiceNo, $"{s.PaymentLabel} · {s.CustomerName} · {s.SaleDate:h:mm tt}", Rs(s.Total)),
                    () => Go(new InvoicePage(sale.Id))));
            }
            Add(Ui.Secondary("All invoices", async (_, _) => await ((AppShell)Shell.Current).OpenAsync("invoices")));
        }
    }
}
