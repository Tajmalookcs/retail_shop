using Shop.App.Preview;

namespace Shop.App.Pages;

public class DashboardPage : BasePage
{
    public DashboardPage() : base("Dashboard") { }

    protected override void Build()
    {
        var head = new HorizontalStackLayout { Spacing = 12 };
        head.Add(Ui.Logo(48, onDark: false));
        var names = new VerticalStackLayout { VerticalOptions = LayoutOptions.Center, Spacing = 2 };
        names.Add(Ui.H1(Store.ShopName));
        names.Add(Ui.Small($"Good day · {DateTime.Now:dddd, d MMMM}"));
        head.Add(names);
        Add(head);

        // Today's sales
        var hero = new VerticalStackLayout { Spacing = 6 };
        hero.Add(new Label { Text = "Today's sales", FontSize = 13, TextColor = Colors.White });
        hero.Add(new Label { Text = Store.Rs(Store.TodaySales), FontSize = 30, FontAttributes = FontAttributes.Bold, TextColor = Colors.White });
        hero.Add(new Label { Text = $"{Store.TodayBills} bills · Profit {Store.Rs(Store.TodayProfit)}", FontSize = 13, TextColor = Colors.White });
        Add(Ui.Card(hero, Ui.Brand, 18));

        Add(Ui.TwoCol(
            Ui.Stat("Cash in hand", Store.Rs(Store.ExpectedCash)),
            Ui.Stat("Bank & wallets", Store.Rs(Store.Accounts.Sum(a => a.Balance))),
            Ui.Stat("Udhaar to receive", Store.Rs(Store.Customers.Sum(c => c.Udhaar))),
            Ui.Stat("Petty cash", Store.Rs(Store.PettyBalance))));

        // Quick actions
        Add(Ui.H2("Quick actions"));
        Add(Ui.TwoCol(
            Ui.Primary("New sale", async (_, _) => await ((AppShell)Shell.Current).OpenAsync("sale")),
            Ui.Secondary("Add product", async (_, _) => await Go(ProductsPage.AddProductForm())),
            Ui.Secondary("Stock in", async (_, _) => await Go(StockPage.StockInForm())),
            Ui.Secondary("Add customer", async (_, _) => await Go(CustomersPage.AddCustomerForm()))));

        // Low stock
        var low = Store.Products.Where(p => p.IsLow).ToList();
        Add(Ui.H2($"Low stock ({low.Count})"));
        foreach (var p in low)
            Add(Ui.Row(new RowData(p.Name, p.Category, "", $"{p.Stock:0} left", true)));

        // Recent bills
        Add(Ui.H2("Recent bills"));
        foreach (var b in Store.Bills.OrderByDescending(b => b.Time).Take(5))
        {
            var bill = b;
            Add(Ui.Row(new RowData(b.No, $"{b.Payment} · {b.Customer} · {b.Time:h:mm tt}", Store.Rs(b.Amount)), () => Go(new InvoicePage(bill))));
        }
        Add(Ui.Secondary("All invoices", async (_, _) => await ((AppShell)Shell.Current).OpenAsync("invoices")));

        Add(Ui.PreviewNote());
    }
}
