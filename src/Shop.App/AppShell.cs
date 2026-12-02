using Microsoft.Maui.Controls.Shapes;
using Shop.App.Pages;
using Shop.App.Data;
using Shop.App.UI;

namespace Shop.App;

/// <summary>App shell with a side menu (logo, shop name and grouped modules).</summary>
public class AppShell : Shell
{
    /// <summary>A menu item. AdminOnly: hidden from cashiers. MainOnly: hidden on non-main counters.</summary>
    private record MenuEntry(string? Head, string Route, string Title, Type? Page, bool AdminOnly = false, bool MainOnly = false, bool Hidden = false);

    private static string _current = "dashboard";

    private static readonly MenuEntry[] Menu =
    {
        new("Sales", "", "", null),
        // Dashboard is not listed: tapping the logo / shop name at the top opens it.
        new(null, "dashboard", "Dashboard", typeof(DashboardPage), AdminOnly: true, MainOnly: true, Hidden: true),
        new(null, "sale", "Sale (POS)", typeof(SalePage)),
        new(null, "invoices", "Invoices", typeof(InvoicesPage)),
        new(null, "returns", "Returns", typeof(ReturnsPage)),

        new("Stock", "", "", null),
        new(null, "products", "Products", typeof(ProductsPage), AdminOnly: true),
        new(null, "stock", "Stock", typeof(StockPage), AdminOnly: true, MainOnly: true),
        new(null, "purchases", "Purchases", typeof(PurchasesPage), AdminOnly: true, MainOnly: true),
        new(null, "suppliers", "Suppliers", typeof(SuppliersPage), AdminOnly: true, MainOnly: true),

        new("People", "", "", null),
        new(null, "customers", "Customers & Udhaar", typeof(CustomersPage)),
        new(null, "employees", "Employees", typeof(EmployeesPage), AdminOnly: true, MainOnly: true),

        new("Money", "", "", null),
        new(null, "cashbank", "Cash & Bank", typeof(CashBankPage), AdminOnly: true, MainOnly: true),
        new(null, "expenses", "Expenses", typeof(ExpensesPage), AdminOnly: true, MainOnly: true),
        new(null, "reports", "Reports", typeof(ReportsPage), AdminOnly: true, MainOnly: true),

        new("System", "", "", null),
        new(null, "users", "Users", typeof(UsersPage), AdminOnly: true),
        new(null, "settings", "Settings", typeof(SettingsPage), AdminOnly: true),
        new(null, "licence", "Licence", typeof(LicencePage), AdminOnly: true),
        new(null, "backup", "Backup & Sync", typeof(BackupPage), AdminOnly: true, MainOnly: true),
    };

    // When the trial/licence has ended only these stay open (reports and backup for the Admin).
    private static readonly string[] OpenWhenLocked = { "licence", "invoices", "reports", "backup" };

    private static bool Visible(MenuEntry m)
    {
        if (Licence.IsLocked)
        {
            if (m.Route == "licence") return true; // everyone sees why the app is locked
            if (!OpenWhenLocked.Contains(m.Route) || !Auth.IsAdmin) return false;
        }
        return (!m.AdminOnly || Auth.IsAdmin) && (!m.MainOnly || AppSettings.IsMainCounter);
    }

    /// <summary>The first screen this user should see.</summary>
    private static string HomeRoute =>
        Licence.IsLocked ? "licence" : Visible(Menu.First(m => m.Route == "dashboard")) ? "dashboard" : "sale";

    public AppShell()
    {
        // Phone: side menu opens with the ☰ button.
        // Desktop: each page shows the side menu itself (BasePage), so it never collapses.
        FlyoutBehavior = Ui.IsDesktop ? FlyoutBehavior.Disabled : FlyoutBehavior.Flyout;
        FlyoutBackgroundColor = Ui.Side;
        Shell.SetBackgroundColor(this, Ui.Brand);
        Shell.SetForegroundColor(this, Ui.OnBrand);
        Shell.SetTitleColor(this, Ui.OnBrand);

        // The user's home screen goes first so the app opens on it.
        _current = HomeRoute;
        foreach (var m in Menu.Where(m => m.Page != null).OrderBy(m => m.Route == _current ? 0 : 1))
        {
            Items.Add(new ShellContent
            {
                Title = m.Route == "dashboard" ? AppSettings.ShopName : m.Title,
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

    /// <summary>The side menu: logo + shop name (tap = Dashboard) and grouped modules.</summary>
    public static View SideMenu()
    {
        var stack = new VerticalStackLayout { Padding = new Thickness(10, 16, 10, 12), Spacing = 1 };

        // Logo + shop name: tapping it opens the Dashboard (cashier / other counter: Sale).
        var logo = Ui.Logo(44, onDark: false);
        var names = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
        // Long shop names wrap onto more lines instead of being cut off.
        names.Add(new Label { Text = AppSettings.ShopName, FontSize = 15, FontAttributes = FontAttributes.Bold, TextColor = Ui.SideTitle, LineBreakMode = LineBreakMode.WordWrap });
        var subtitle = AppSettings.MenuSubtitle;
        if (subtitle.Length > 0)
            names.Add(new Label { Text = subtitle, FontSize = 11, TextColor = Ui.SideText, LineBreakMode = LineBreakMode.WordWrap });
        bool homeActive = _current == "dashboard";
        var header = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 10,
            Padding = new Thickness(6, 6, 6, 8)
        };
        logo.VerticalOptions = LayoutOptions.Start;
        header.Add(logo, 0, 0);
        header.Add(names, 1, 0);
        var headerBox = new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 10 },
            BackgroundColor = homeActive ? Ui.SideLine : Colors.Transparent,
            Content = header
        };
        var homeTap = new TapGestureRecognizer();
        homeTap.Tapped += async (_, _) => await ((AppShell)Shell.Current).OpenAsync(DashboardOrSale);
        headerBox.GestureRecognizers.Add(homeTap);
        stack.Add(headerBox);

        for (int i = 0; i < Menu.Length; i++)
        {
            var m = Menu[i];
            if (m.Head != null)
            {
                // Show a group heading only if something under it is visible.
                var any = Menu.Skip(i + 1).TakeWhile(x => x.Head == null).Any(x => !x.Hidden && Visible(x));
                if (!any) continue;
                stack.Add(new Label
                {
                    Text = m.Head.ToUpperInvariant(), FontSize = 10, FontAttributes = FontAttributes.Bold,
                    TextColor = Ui.SideHead, Margin = new Thickness(10, 10, 0, 2), CharacterSpacing = 0.6
                });
                continue;
            }

            if (m.Hidden || !Visible(m)) continue;
            var title = m.Route == "sale" ? AppSettings.SaleMenuTitle : m.Title;
            bool active = m.Route == _current;
            var item = new Border
            {
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = 8 },
                BackgroundColor = active ? Ui.SideActive : Colors.Transparent,
                Padding = new Thickness(10, 0),
                HeightRequest = Ui.MenuItemHeight,
                Content = new Label
                {
                    Text = title, FontSize = 14, VerticalOptions = LayoutOptions.Center,
                    MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation,
                    TextColor = active ? Ui.SideActiveText : Ui.SideText,
                    FontAttributes = active ? FontAttributes.Bold : FontAttributes.None
                }
            };
            var route = m.Route;
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await ((AppShell)Shell.Current).OpenAsync(route);
            item.GestureRecognizers.Add(tap);
            stack.Add(item);
        }

        // Logged-in user, change password, log out
        stack.Add(new BoxView { HeightRequest = 1, Color = Ui.SideLine, Margin = new Thickness(6, 10, 6, 6) });
        stack.Add(new Label
        {
            Text = $"{Auth.CurrentName} · {Auth.Current?.Role}", FontSize = 12, FontAttributes = FontAttributes.Bold,
            TextColor = Ui.SideTitle, Margin = new Thickness(10, 0, 0, 2)
        });
        stack.Add(SideLink("Change password", async () => await Shell.Current.Navigation.PushAsync(AccountForms.ChangePassword())));
        stack.Add(SideLink("Log out", async () =>
        {
            if (await Shell.Current.DisplayAlert("Log out", $"Log out {Auth.CurrentName}?", "Log out", "Cancel"))
                LoginPage.LogoutToLogin();
        }));

        return new ScrollView { Content = stack, BackgroundColor = Ui.Side };
    }

    /// <summary>Where the logo goes: Dashboard for the Admin on the main counter, otherwise Sale (or Licence when locked).</summary>
    private static string DashboardOrSale => HomeRoute;

    private static View SideLink(string text, Func<Task> onTap)
    {
        var label = new Label { Text = text, FontSize = 13, TextColor = Ui.SideText, Padding = new Thickness(10, 7) };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) =>
        {
            if (Shell.Current is AppShell shell) shell.FlyoutIsPresented = false;
            await onTap();
        };
        label.GestureRecognizers.Add(tap);
        return label;
    }

    private bool _reminderShown;

    /// <summary>Last 3 days of the trial / licence: remind the Admin once when the app opens.</summary>
    protected override void OnAppearing()
    {
        base.OnAppearing();
        if (_reminderShown) return;
        _reminderShown = true;
        var reminder = Auth.IsAdmin ? Licence.LoginReminder : null;
        if (reminder != null)
            Dispatcher.DispatchDelayed(TimeSpan.FromMilliseconds(800), async () => await DisplayAlert("Licence", reminder, "OK"));
    }

    public async Task OpenAsync(string route)
    {
        _current = route;
        FlyoutIsPresented = false;
        BuildMenu();
        await GoToAsync("//" + route);
    }
}
