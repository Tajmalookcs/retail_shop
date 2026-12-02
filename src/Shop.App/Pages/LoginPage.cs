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

    private void Build()
    {
        bool firstRun = !Auth.AnyUsers();

        var stack = new VerticalStackLayout { Spacing = 14, Padding = new Thickness(24), MaximumWidthRequest = 420 };

        var logo = Ui.Logo(64, onDark: false);
        logo.HorizontalOptions = LayoutOptions.Center;
        stack.Add(logo);
        stack.Add(new Label { Text = AppSettings.ShopName, FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink, HorizontalTextAlignment = TextAlignment.Center });
        stack.Add(new Label
        {
            Text = firstRun ? "New installation – dealer setup" : "Please log in",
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
            // Dealer Setup: done by the dealer for each new client. Starts the 15-day trial.
            var code = Ui.Input("Dealer setup code");
            code.IsPassword = true;
            var shop = Ui.Input("e.g. Al Fareed Cash & Carry");
            var owner = Ui.Input("Owner name");
            var address = Ui.Input("Shop address");
            var phone = Ui.Input("Shop phone", Keyboard.Telephone);
            var ntn = Ui.Input("7 or 13 digits (optional)", Keyboard.Numeric);
            var strn = Ui.Input("Optional", Keyboard.Numeric);
            var province = new Picker { Title = "Province", TextColor = Ui.Ink, BackgroundColor = Colors.White };
            foreach (var pv in FbrLists.Provinces) province.Items.Add(pv);
            province.SelectedIndex = 0;
            var confirm = Ui.Input("Type the password again");
            confirm.IsPassword = true;
            var dealerName = Ui.Input("Your name or company");
            dealerName.Text = Licence.DealerName == Licence.DefaultDealerName ? "" : Licence.DealerName;
            var dealerPhone = Ui.Input("Your phone / WhatsApp", Keyboard.Telephone);
            dealerPhone.Text = Licence.DealerPhone;
            var dealerEmail = Ui.Input("Your email", Keyboard.Email);
            dealerEmail.Text = Licence.DealerEmail;

            stack.Add(Ui.H2("Dealer setup"));
            stack.Add(Ui.Field("Dealer setup code", code));
            stack.Add(Ui.H2("Client business"));
            stack.Add(Ui.Field("Shop / business name", shop));
            stack.Add(Ui.Field("Owner name", owner));
            stack.Add(Ui.Field("Address", address));
            stack.Add(Ui.Field("Phone", phone));
            stack.Add(Ui.Field("NTN or CNIC", ntn));
            stack.Add(Ui.Field("STRN", strn));
            stack.Add(Ui.Field("Province", province));
            stack.Add(Ui.H2("Client's Admin login"));
            stack.Add(Ui.Field("Username", username));
            stack.Add(Ui.Field("Password", password));
            stack.Add(Ui.Field("Confirm password", confirm));
            stack.Add(Ui.H2("Your contact (shown to the client for registration)"));
            stack.Add(Ui.Field("Dealer name", dealerName));
            stack.Add(Ui.Field("Dealer phone / WhatsApp", dealerPhone));
            stack.Add(Ui.Field("Dealer email", dealerEmail));
            stack.Add(error);
            stack.Add(Ui.Primary($"Finish setup – start {Licence.TrialDays}-day trial", (_, _) =>
            {
                try
                {
                    if (!Licence.CheckDealerCode(code.Text ?? "")) throw new InvalidOperationException("Wrong dealer setup code.");
                    if (string.IsNullOrWhiteSpace(shop.Text)) throw new InvalidOperationException("Please enter the shop name.");
                    if ((password.Text ?? "") != (confirm.Text ?? "")) throw new InvalidOperationException("The passwords don't match.");
                    var ntnText = (ntn.Text ?? "").Trim();
                    if (ntnText.Length > 0 && ntnText.Length is not (7 or 13)) throw new InvalidOperationException("NTN must be 7 digits or CNIC 13 digits.");

                    Auth.CreateUser(username.Text ?? "", owner.Text ?? "", Roles.Admin, password.Text ?? "");
                    AppSettings.Save(new Dictionary<string, string>
                    {
                        ["ShopName"] = shop.Text!.Trim(),
                        ["OwnerName"] = owner.Text?.Trim() ?? "",
                        ["Address"] = address.Text?.Trim() ?? "",
                        ["Phone"] = phone.Text?.Trim() ?? "",
                        ["Ntn"] = ntnText,
                        ["Strn"] = strn.Text?.Trim() ?? "",
                        ["Province"] = province.SelectedItem as string ?? "Punjab",
                        ["DealerName"] = string.IsNullOrWhiteSpace(dealerName.Text) ? Licence.DefaultDealerName : dealerName.Text.Trim(),
                        ["DealerPhone"] = dealerPhone.Text?.Trim() ?? "",
                        ["DealerEmail"] = dealerEmail.Text?.Trim() ?? ""
                    });
                    Licence.StartTrial();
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
            stack.Add(Ui.Small("This screen is for the dealer. The client's trial starts when setup is finished."));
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

        var card = Ui.Card(stack, padding: 8);
        card.MaximumWidthRequest = 440;
        card.HorizontalOptions = LayoutOptions.Center;
        card.VerticalOptions = LayoutOptions.Center;
        card.Margin = new Thickness(16, 40);

        Content = new ScrollView { Content = card };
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
