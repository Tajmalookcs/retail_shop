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
            Text = firstRun ? "Welcome! Create the Admin account to start." : "Please log in",
            FontSize = 14, TextColor = Ui.Muted, HorizontalTextAlignment = TextAlignment.Center
        });

        var error = new Label { TextColor = Ui.WarnInk, FontSize = 13, HorizontalTextAlignment = TextAlignment.Center, IsVisible = false };

        var username = Ui.Input("Username");
        username.Text = firstRun ? "admin" : Auth.LastUsername;
        var password = Ui.Input("Password");
        password.IsPassword = true;

        stack.Add(Ui.Field("Username", username));
        if (firstRun)
        {
            var display = Ui.Input("e.g. Owner name");
            var confirm = Ui.Input("Type the password again");
            confirm.IsPassword = true;
            stack.Add(Ui.Field("Your name", display));
            stack.Add(Ui.Field("Password", password));
            stack.Add(Ui.Field("Confirm password", confirm));
            stack.Add(error);
            stack.Add(Ui.Primary("Create Admin and log in", (_, _) =>
            {
                try
                {
                    if ((password.Text ?? "") != (confirm.Text ?? "")) throw new InvalidOperationException("The passwords don't match.");
                    Auth.CreateUser(username.Text ?? "", display.Text ?? "", Roles.Admin, password.Text ?? "");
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
            stack.Add(Ui.Small("Keep this password safe. The Admin can add cashiers later in Users."));
        }
        else
        {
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
