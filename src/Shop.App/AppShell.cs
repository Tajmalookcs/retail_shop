using Microsoft.Maui.Controls.Shapes;
using Shop.App.Pages;
using Shop.App.Data;
using Shop.App.UI;

namespace Shop.App;

/// <summary>App shell with a side menu (logo, shop name and grouped modules).</summary>
public class AppShell : Shell
{
    private record MenuEntry(string? Head, string Route, string Title, Type? Page, bool MainOnly);

    private static string _current = "dashboard";

    private static readonly MenuEntry[] Menu =
    {
        new("Sales", "", "", null, false),
        new(null, "dashboard", "Dashboard", typeof(DashboardPage), true),
        new(null, "sale", "Sale (POS)", typeof(SalePage), false),
        new(null, "invoices", "Invoices", typeof(InvoicesPage), false),
        new(null, "returns", "Returns", typeof(ReturnsPage), false),

        new("Stock", "", "", null, false),
        new(null, "products", "Products", typeof(ProductsPage), false),
        new(null, "stock", "Stock", typeof(StockPage), true),
        new(null, "purchases", "Purchases", typeof(PurchasesPage), true),
        new(null, "suppliers", "Suppliers", typeof(SuppliersPage), true),

        new("People", "", "", null, false),
        new(null, "customers", "Customers & Udhaar", typeof(CustomersPage), false),
        new(null, "employees", "Employees", typeof(EmployeesPage), true),

        new("Money", "", "", null, true),
        new(null, "cashbank", "Cash & Bank", typeof(CashBankPage), true),
        new(null, "expenses", "Expenses", typeof(ExpensesPage), true),
        new(null, "reports", "Reports", typeof(ReportsPage), true),

        new("System", "", "", null, false),
        new(null, "settings", "Settings", typeof(SettingsPage), false),
        new(null, "backup", "Backup & Sync", typeof(BackupPage), true),
    };

    public AppShell()
    {
        // Phone: side menu opens with the ☰ button.
        // Desktop: each page shows the side menu itself (BasePage), so it never collapses.
        FlyoutBehavior = Ui.IsDesktop ? FlyoutBehavior.Disabled : FlyoutBehavior.Flyout;
        FlyoutBackgroundColor = Ui.Side;
        Shell.SetBackgroundColor(this, Ui.Brand);
        Shell.SetForegroundColor(this, Colors.White);
        Shell.SetTitleColor(this, Colors.White);

        foreach (var m in Menu.Where(m => m.Page != null))
        {
            Items.Add(new ShellContent
            {
                Title = m.Title,
                Route = m.Route,
                ContentTemplate = new DataTemplate(m.Page!)
            });
        }

        BuildMenu();
    }

    /// <summary>Rebuilds the side menu (called after settings change).</summary>
    public void BuildMenu()
    {
        if (Ui.IsDesktop)
        {
            (CurrentPage as BasePage)?.RefreshSideMenu();
            return;
        }
        FlyoutContent = SideMenu();
    }

    /// <summary>The side menu: logo, shop name and grouped modules.</summary>
    public static View SideMenu()
    {
        var stack = new VerticalStackLayout { Padding = new Thickness(12, 24, 12, 16), Spacing = 2 };

        // Logo + shop name
        var logo = Ui.Logo(52, onDark: true);
        var names = new VerticalStackLayout { Spacing = 2, VerticalOptions = LayoutOptions.Center };
        names.Add(new Label { Text = AppSettings.ShopName, FontSize = 16, FontAttributes = FontAttributes.Bold, TextColor = Colors.White });
        names.Add(new Label { Text = AppSettings.MultiCounter ? AppSettings.CounterName : "Single counter", FontSize = 12, TextColor = Ui.SideText });
        var header = new HorizontalStackLayout { Spacing = 12, Padding = new Thickness(6, 0, 6, 12) };
        header.Add(logo);
        header.Add(names);
        stack.Add(header);

        bool main = AppSettings.IsMainCounter;
        foreach (var m in Menu)
        {
            if (m.MainOnly && !main) continue;

            if (m.Head != null)
            {
                stack.Add(new Label
                {
                    Text = m.Head.ToUpperInvariant(), FontSize = 11, FontAttributes = FontAttributes.Bold,
                    TextColor = Ui.SideHead, Margin = new Thickness(10, 14, 0, 4), CharacterSpacing = 0.6
                });
                continue;
            }

            var title = m.Route == "sale" ? AppSettings.SaleMenuTitle : m.Title;
            bool active = m.Route == _current;
            var item = new Border
            {
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 10 },
                BackgroundColor = active ? Ui.SideActive : Colors.Transparent,
                Padding = new Thickness(12, 0),
                HeightRequest = 44,
                Content = new Label
                {
                    Text = title, FontSize = 15, VerticalOptions = LayoutOptions.Center,
                    TextColor = active ? Colors.White : Ui.SideText,
                    FontAttributes = active ? FontAttributes.Bold : FontAttributes.None
                }
            };
            var route = m.Route;
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await ((AppShell)Shell.Current).OpenAsync(route);
            item.GestureRecognizers.Add(tap);
            stack.Add(item);
        }

        stack.Add(new Label
        {
            Text = "● Saved on this device", FontSize = 12, TextColor = Ui.SideText,
            Margin = new Thickness(10, 16, 0, 0)
        });

        return new ScrollView { Content = stack, BackgroundColor = Ui.Side };
    }

    public async Task OpenAsync(string route)
    {
        _current = route;
        FlyoutIsPresented = false;
        BuildMenu();
        await GoToAsync("//" + route);
    }
}
