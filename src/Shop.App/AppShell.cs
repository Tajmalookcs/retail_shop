using Microsoft.Maui.Controls.Shapes;
using Shop.App.Pages;
using Shop.App.Data;
using Shop.App.UI;

namespace Shop.App;

/// <summary>App shell with a side menu (logo, shop name and grouped modules).</summary>
public class AppShell : Shell
{
    /// <summary>A menu item. AdminOnly: hidden from cashiers. MainOnly: hidden on non-main counters.</summary>
    private record MenuEntry(string? Head, string Route, string Title, Type? Page, bool AdminOnly = false, bool MainOnly = false, bool Hidden = false, string Icon = "");

    private static string _current = "dashboard";

    private static readonly MenuEntry[] Menu =
    {
        new("Sales", "", "", null),
        // Dashboard is not listed: tapping the logo / shop name at the top opens it.
        new(null, "dashboard", "Dashboard", typeof(DashboardPage), AdminOnly: true, MainOnly: true, Hidden: true, Icon: Ui.Glyph.Home),
        new(null, "sale", "Sale (POS)", typeof(SalePage), Icon: Ui.Glyph.Cart),
        new(null, "invoices", "Invoices", typeof(InvoicesPage), Icon: Ui.Glyph.Receipt),
        new(null, "returns", "Returns", typeof(ReturnsPage), Icon: Ui.Glyph.Return),

        new("Stock", "", "", null),
        new(null, "products", "Products", typeof(ProductsPage), AdminOnly: true, Icon: Ui.Glyph.Package),
        new(null, "stock", "Stock", typeof(StockPage), AdminOnly: true, MainOnly: true, Icon: Ui.Glyph.Stack),
        new(null, "purchases", "Purchases", typeof(PurchasesPage), AdminOnly: true, MainOnly: true, Icon: Ui.Glyph.Truck),
        new(null, "suppliers", "Suppliers", typeof(SuppliersPage), AdminOnly: true, MainOnly: true, Icon: Ui.Glyph.Store),

        new("People", "", "", null),
        new(null, "customers", "Customers & Udhaar", typeof(CustomersPage), Icon: Ui.Glyph.Users),
        new(null, "employees", "Employees", typeof(EmployeesPage), AdminOnly: true, MainOnly: true, Icon: Ui.Glyph.Badge),

        new("Money", "", "", null),
        new(null, "cashbank", "Cash & Bank", typeof(CashBankPage), AdminOnly: true, MainOnly: true, Icon: Ui.Glyph.Wallet),
        new(null, "expenses", "Expenses", typeof(ExpensesPage), AdminOnly: true, MainOnly: true, Icon: Ui.Glyph.Coins),
        new(null, "reports", "Reports", typeof(ReportsPage), AdminOnly: true, MainOnly: true, Icon: Ui.Glyph.Chart),

        new("System", "", "", null),
        new(null, "users", "Users", typeof(UsersPage), AdminOnly: true, Icon: Ui.Glyph.UserCog),
        new(null, "settings", "Settings", typeof(SettingsPage), AdminOnly: true, Icon: Ui.Glyph.Settings),
        new(null, "licence", "Licence", typeof(LicencePage), AdminOnly: true, Icon: Ui.Glyph.Licence),
        new(null, "backup", "Backup & Sync", typeof(BackupPage), AdminOnly: true, MainOnly: true, Icon: Ui.Glyph.Cloud),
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
        FlyoutBackgroundColor = Ui.Bg;
        Shell.SetBackgroundColor(this, Ui.Bg);
        Shell.SetForegroundColor(this, Ui.Ink);
        Shell.SetTitleColor(this, Ui.Ink);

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

    /// <summary>The side menu: app mark + shop name (tap = Dashboard) and the modules with icons.</summary>
    public static View SideMenu()
    {
        var stack = new VerticalStackLayout { Padding = new Thickness(10, 16, 10, 14), Spacing = 2 };

        // App mark + shop name: tapping it opens the Dashboard (cashier / other counter: Sale).
        var names = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
        // Long shop names wrap onto more lines instead of being cut off.
        names.Add(new Label { Text = AppSettings.ShopName, FontSize = 15, FontFamily = Ui.FontStrong, TextColor = Ui.Ink, LineBreakMode = LineBreakMode.WordWrap });
        var subtitle = AppSettings.MenuSubtitle;
        if (subtitle.Length > 0)
            names.Add(new Label { Text = subtitle, FontSize = 11, TextColor = Ui.Muted, LineBreakMode = LineBreakMode.WordWrap });
        bool homeActive = _current == "dashboard";
        var header = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) },
            ColumnSpacing = 10,
            Padding = new Thickness(8)
        };
        var mark = Ui.AppMark(40);
        mark.VerticalOptions = LayoutOptions.Start;
        header.Add(mark, 0, 0);
        header.Add(names, 1, 0);
        var headerBox = new Border
        {
            StrokeThickness = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 18 },
            BackgroundColor = homeActive ? Ui.SideActive : Colors.Transparent,
            Margin = new Thickness(0, 0, 0, 8),
            Content = header
        };
        var homeTap = new TapGestureRecognizer();
        homeTap.Tapped += async (_, _) => await ((AppShell)Shell.Current).OpenAsync(DashboardOrSale);
        headerBox.GestureRecognizers.Add(homeTap);
        stack.Add(headerBox);

        bool firstGroup = true;
        for (int i = 0; i < Menu.Length; i++)
        {
            var m = Menu[i];
            if (m.Head != null)
            {
                // A small gap between groups (only if something under it is visible).
                var any = Menu.Skip(i + 1).TakeWhile(x => x.Head == null).Any(x => !x.Hidden && Visible(x));
                if (!any) continue;
                if (!firstGroup) stack.Add(new BoxView { HeightRequest = 1, Color = Ui.Line, Margin = new Thickness(14, 6) });
                firstGroup = false;
                continue;
            }

            if (m.Hidden || !Visible(m)) continue;
            var title = m.Route == "sale" ? AppSettings.SaleMenuTitle : m.Title;
            bool active = m.Route == _current;
            var row = new HorizontalStackLayout { Spacing = 12, VerticalOptions = LayoutOptions.Center };
            row.Add(Ui.Icon(m.Icon, 18, active ? Ui.Ink : Ui.Muted));
            row.Add(new Label
            {
                Text = title, FontSize = 14, VerticalOptions = LayoutOptions.Center,
                MaxLines = 1, LineBreakMode = LineBreakMode.TailTruncation, TextColor = Ui.Ink,
                FontFamily = active ? Ui.FontStrong : Ui.Font
            });
            var item = new Border
            {
                StrokeThickness = 0,
                StrokeShape = new RoundRectangle { CornerRadius = Ui.MenuItemHeight / 2 },
                BackgroundColor = active ? Ui.SideActive : Colors.Transparent,
                Padding = new Thickness(14, 0),
                HeightRequest = Ui.MenuItemHeight,
                Content = row
            };
            var route = m.Route;
            var tap = new TapGestureRecognizer();
            tap.Tapped += async (_, _) => await ((AppShell)Shell.Current).OpenAsync(route);
            item.GestureRecognizers.Add(tap);
            stack.Add(item);
        }

        // Logged-in user, change password, log out
        stack.Add(new BoxView { HeightRequest = 1, Color = Ui.Line, Margin = new Thickness(14, 10, 14, 6) });
        stack.Add(new Label
        {
            Text = $"{Auth.CurrentName} · {Auth.Current?.Role}", FontSize = 12, FontFamily = Ui.FontStrong,
            TextColor = Ui.Ink, Margin = new Thickness(14, 0, 0, 2)
        });
        stack.Add(SideLink(Ui.Glyph.Key, "Change password", async () => await Shell.Current.Navigation.PushAsync(AccountForms.ChangePassword())));
        stack.Add(SideLink(Ui.Glyph.Logout, "Log out", async () =>
        {
            if (await Shell.Current.DisplayAlert("Log out", $"Log out {Auth.CurrentName}?", "Log out", "Cancel"))
                LoginPage.LogoutToLogin();
        }));

        return new ScrollView { Content = stack };
    }

    /// <summary>Where the logo goes: Dashboard for the Admin on the main counter, otherwise Sale (or Licence when locked).</summary>
    private static string DashboardOrSale => HomeRoute;

    private static View SideLink(string glyph, string text, Func<Task> onTap)
    {
        var label = new HorizontalStackLayout { Spacing = 12, Padding = new Thickness(14, 7) };
        label.Add(Ui.Icon(glyph, 16, Ui.Muted));
        label.Add(new Label { Text = text, FontSize = 13, TextColor = Ui.Muted, VerticalOptions = LayoutOptions.Center });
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
