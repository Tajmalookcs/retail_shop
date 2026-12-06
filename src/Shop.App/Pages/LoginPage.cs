using Shop.App.Data;
using Shop.App.UI;
using Shop.Core.Models;

namespace Shop.App.Pages;

/// <summary>
/// Shown when the app opens. First run (no users yet): create the Admin account.
/// After that: username, password and "Remember me".
/// </summary>
public class LoginPage : ContentPage
{
    public LoginPage()
    {
        BackgroundColor = Ui.Bg;
        Shell.SetNavBarIsVisible(this, false);
        Build();
    }

    /// <summary>Opens the main app after a successful login.</summary>
    public static void EnterApp()
    {
        var window = Application.Current?.Windows.FirstOrDefault();
        Licence.Refresh();
        if (window != null) window.Page = new AppShell();
    }

    /// <summary>Logs out and returns to the login screen.</summary>
    public static void LogoutToLogin()
    {
        Auth.Logout();
        var window = Application.Current?.Windows.FirstOrDefault();
        if (window != null) window.Page = new LoginPage();
    }

    /// <summary>First start: the owner chose "Start a new shop" (otherwise the two choices are shown).</summary>
    private bool _newShopChosen;

    private void Build()
    {
        bool firstRun = !Auth.AnyUsers();
        if (firstRun && !_newShopChosen)
        {
            BuildFirstChoice();
            return;
        }

        var stack = new VerticalStackLayout { Spacing = 14, Padding = new Thickness(24), MaximumWidthRequest = 420 };

        var logo = Ui.Logo(64, onDark: false);
        logo.HorizontalOptions = LayoutOptions.Center;
        stack.Add(logo);
        stack.Add(new Label { Text = AppSettings.ShopName, FontSize = 24, FontFamily = Ui.FontStrong, TextColor = Ui.Ink, HorizontalTextAlignment = TextAlignment.Center });
        stack.Add(new Label
        {
            Text = firstRun ? "Welcome! Set up your business to start the free trial." : "Please log in",
            FontSize = 14, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center
        });

        var error = new Label { TextColor = Ui.WarnInk, FontSize = 13, HorizontalTextAlignment = TextAlignment.Center, IsVisible = false };

        var username = Ui.Input("Username");
        username.Text = firstRun ? "admin" : Auth.LastUsername;
        if (!firstRun) stack.Add(new Label { Text = $"{Licence.StatusText} · Installation ID {Licence.InstallIdText}", FontSize = 12, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center });
        var password = Ui.Input("Password");
        password.IsPassword = true;

        if (firstRun)
        {
            // First start: business details + Admin login. Anyone can do this (e.g. a demo user).
            // Afterwards business details can only be changed with the developer code.
            var shop = Ui.Input("e.g. Al Fareed Cash & Carry");
            var activity = Ui.Input("e.g. General Store, Garments, Pharmacy");
            var owner = Ui.Input("Owner name");
            var address = Ui.Input("Shop address");
            var city = Ui.Input("City");
            var phone = Ui.Input("Shop phone", Keyboard.Telephone);
            var email = Ui.Input("Email (optional)", Keyboard.Email);
            var ntn = Ui.Input("7 or 13 digits (optional)", Keyboard.Numeric);
            var strn = Ui.Input("Optional", Keyboard.Numeric);
            var province = Ui.Picker("Province");
            foreach (var pv in FbrLists.Provinces) province.Items.Add(pv);
            province.SelectedIndex = 0;
            var confirm = Ui.Input("Type the password again");
            confirm.IsPassword = true;

            stack.Add(Ui.H2("Business details"));
            stack.Add(Ui.Small("Please check carefully: after setup these can only be changed by the developer."));
            stack.Add(Ui.Field("Shop / business name", shop));
            stack.Add(Ui.Field("Business activity", activity));
            stack.Add(Ui.Field("Owner name", owner));
            stack.Add(Ui.Field("Address", address));
            stack.Add(Ui.Field("City", city));
            stack.Add(Ui.Field("Phone", phone));
            stack.Add(Ui.Field("Email", email));
            stack.Add(Ui.Field("NTN or CNIC", ntn));
            stack.Add(Ui.Field("STRN", strn));
            stack.Add(Ui.Field("Province", province));
            stack.Add(Ui.H2("Admin login"));
            stack.Add(Ui.Field("Username", username));
            stack.Add(Ui.Field("Password", password));
            stack.Add(Ui.Field("Confirm password", confirm));
            stack.Add(error);
            stack.Add(Ui.Primary($"Finish setup – start {Licence.TrialDays}-day trial", (_, _) =>
            {
                try
                {
                    if (string.IsNullOrWhiteSpace(shop.Text)) throw new InvalidOperationException("Please enter the shop / business name.");
                    if (string.IsNullOrWhiteSpace(phone.Text)) throw new InvalidOperationException("Please enter the shop phone.");
                    if ((password.Text ?? "") != (confirm.Text ?? "")) throw new InvalidOperationException("The passwords don't match.");
                    var ntnText = (ntn.Text ?? "").Trim();
                    if (ntnText.Length > 0 && ntnText.Length is not (7 or 13)) throw new InvalidOperationException("NTN must be 7 digits or CNIC 13 digits.");

                    Auth.CreateUser(username.Text ?? "", owner.Text ?? "", Roles.Admin, password.Text ?? "");
                    AppSettings.Save(new Dictionary<string, string>
                    {
                        ["ShopName"] = shop.Text!.Trim(),
                        ["BusinessActivity"] = activity.Text?.Trim() ?? "",
                        ["OwnerName"] = owner.Text?.Trim() ?? "",
                        ["Address"] = address.Text?.Trim() ?? "",
                        ["City"] = city.Text?.Trim() ?? "",
                        ["Phone"] = phone.Text!.Trim(),
                        ["Email"] = email.Text?.Trim() ?? "",
                        ["Ntn"] = ntnText,
                        ["Strn"] = strn.Text?.Trim() ?? "",
                        ["Province"] = province.SelectedItem as string ?? "Punjab"
                    });
                    Licence.StartTrial();
                    AppSettings.UpdateWindowTitle();
                    var fail = Auth.Login(username.Text ?? "", password.Text ?? "", remember: false);
                    if (fail != null) throw new InvalidOperationException(fail);
                    EnterApp();
                }
                catch (Exception ex)
                {
                    error.Text = ex.Message;
                    error.IsVisible = true;
                }
            }));
            stack.Add(Ui.Small($"Developer: {Licence.DeveloperContact}"));
        }
        else
        {
            stack.Add(Ui.Field("Username", username));
            var remember = new CheckBox { Color = Ui.Brand, VerticalOptions = LayoutOptions.Center };
            var rememberRow = new HorizontalStackLayout { Spacing = 6 };
            rememberRow.Add(remember);
            var rememberLabel = new Label { Text = "Remember me on this device", FontSize = 14, TextColor = Ui.Ink, VerticalOptions = LayoutOptions.Center };
            var tap = new TapGestureRecognizer();
            tap.Tapped += (_, _) => remember.IsChecked = !remember.IsChecked;
            rememberLabel.GestureRecognizers.Add(tap);
            rememberRow.Add(rememberLabel);

            void DoLogin()
            {
                var fail = Auth.Login(username.Text ?? "", password.Text ?? "", remember.IsChecked);
                if (fail != null)
                {
                    error.Text = fail;
                    error.IsVisible = true;
                    password.Text = "";
                    return;
                }
                EnterApp();
            }

            password.Completed += (_, _) => DoLogin();
            stack.Add(Ui.Field("Password", password));
            stack.Add(rememberRow);
            stack.Add(error);
            stack.Add(Ui.Primary("Log in", (_, _) => DoLogin()));
            stack.Add(Ui.Small("Forgot your password? Ask the Admin to set a new one in Users."));
        }

        var card = Ui.Card(stack, null, new Thickness(8));
        card.StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 28 };
        card.MaximumWidthRequest = 440;
        card.HorizontalOptions = LayoutOptions.Center;
        card.VerticalOptions = LayoutOptions.Center;
        card.Margin = new Thickness(16, 40);

        // Spatial UI: floating card over the violet glow.
        var area = new Grid { Background = Ui.Glow() };
        area.Add(new ScrollView { Content = card });
        Content = area;
    }

    /// <summary>
    /// Very first start: is this the shop's first device, or does the shop already use My Store
    /// on another PC or phone (then it joins through Google Drive sync)?
    /// </summary>
    private void BuildFirstChoice()
    {
        var stack = new VerticalStackLayout { Spacing = 14, Padding = new Thickness(20), MaximumWidthRequest = 460 };
        var logo = Ui.Logo(64, onDark: false);
        logo.HorizontalOptions = LayoutOptions.Center;
        stack.Add(logo);
        stack.Add(new Label { Text = "Welcome to My Store", FontSize = 26, FontFamily = Ui.FontStrong, TextColor = Ui.Ink, HorizontalTextAlignment = TextAlignment.Center });
        stack.Add(new Label
        {
            Text = "Is this the shop's first device, or does the shop already use My Store on another PC or phone?",
            FontSize = 14, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center
        });

        var newShop = new VerticalStackLayout { Spacing = 8 };
        newShop.Add(Ui.H2("Start a new shop"));
        newShop.Add(Ui.Small($"Enter business details and create the Admin login. {Licence.TrialDays}-day trial starts."));
        newShop.Add(Ui.Primary("Start a new shop", (_, _) =>
        {
            _newShopChosen = true;
            Build();
        }));
        stack.Add(Ui.Card(newShop, null, 18));

        var join = new VerticalStackLayout { Spacing = 8 };
        join.Add(Ui.H2("Join an existing shop"));
        join.Add(Ui.Small("Sign in with the shop's Google account. Products, customers, users and sales are copied from the other device."));
        join.Add(Ui.Secondary("Join an existing shop", (_, _) =>
        {
            var window = Application.Current?.Windows.FirstOrDefault();
            if (window != null) window.Page = new JoinShopPage();
        }));
        stack.Add(Ui.Card(join, null, 18));
        stack.Add(Ui.Small($"Developer: {Licence.DeveloperContact}"));

        stack.HorizontalOptions = LayoutOptions.Center;
        stack.Margin = new Thickness(0, 30);
        var area = new Grid { Background = Ui.Glow() };
        area.Add(new ScrollView { Content = stack });
        Content = area;
    }
}

/// <summary>Any logged-in user changes their own password.</summary>
public static class AccountForms
{
    public static Page ChangePassword() => new FormPage("Change password", f =>
    {
        f.Note($"Logged in as {Auth.CurrentName} ({Auth.Current?.Role}).");
        f.Password("current", "Current password");
        f.Password("new", "New password");
        f.Password("confirm", "Confirm new password");
    }, "Change password", f => Auth.ChangePassword(f.Get("current"), f.Get("new"), f.Get("confirm")));
}
