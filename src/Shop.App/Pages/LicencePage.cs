using Shop.App.Data;
using Shop.App.UI;

namespace Shop.App.Pages;

/// <summary>Settings → Licence: trial / registration status, Installation ID, dealer contact, enter key.</summary>
public class LicencePage : BasePage
{
    public LicencePage() : base("Licence") { }

    protected override void Build()
    {
        Licence.Refresh();
        Add(Ui.H1("Licence"));

        var color = Licence.IsLocked ? Ui.WarnInk : Ui.Brand;
        var status = new VerticalStackLayout { Spacing = 6 };
        status.Add(new Label { Text = Licence.StatusText, FontSize = 20, FontAttributes = FontAttributes.Bold, TextColor = Colors.White });
        if (Licence.IsLocked)
            status.Add(new Label { Text = Licence.LockedMessage, FontSize = 14, TextColor = Colors.White });
        Add(Ui.Card(status, color, 18));

        Add(Ui.H2("Installation ID"));
        Add(Ui.Small("Send this ID to your dealer to get a licence key."));
        var idLabel = new Label { Text = Licence.InstallIdText, FontSize = 22, FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink, FontFamily = "Consolas" };
        Add(Ui.Card(idLabel));
        Add(Ui.TwoCol(
            Ui.Secondary("Copy ID", async (_, _) =>
            {
                await Clipboard.Default.SetTextAsync(Licence.InstallIdText);
                await Info("Installation ID copied.");
            }),
            Ui.Secondary("Send ID", async (_, _) =>
            {
                await Share.Default.RequestAsync(new ShareTextRequest
                {
                    Title = "Installation ID",
                    Text = $"{AppSettings.ShopName}\nRetail Shop Installation ID: {Licence.InstallIdText}"
                });
            })));

        Add(Ui.H2("Dealer"));
        Add(Ui.Card(new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Ui.Body(Licence.DealerName),
                Ui.Small(string.Join(" · ", new[] { Licence.DealerPhone, Licence.DealerEmail }.Where(x => x.Length > 0)))
            }
        }));
        var phoneDigits = new string(Licence.DealerPhone.Where(char.IsDigit).ToArray());
        if (phoneDigits.Length >= 10)
        {
            var wa = phoneDigits.StartsWith('0') ? "92" + phoneDigits[1..] : phoneDigits;
            Add(Ui.Secondary("Message dealer on WhatsApp", async (_, _) =>
            {
                var text = Uri.EscapeDataString($"Please register my software. Shop: {AppSettings.ShopName}. Installation ID: {Licence.InstallIdText}");
                await Launcher.Default.OpenAsync($"https://wa.me/{wa}?text={text}");
            }));
        }

        Add(Ui.H2("Enter licence key"));
        var key = new Editor
        {
            Placeholder = "Paste the licence key from your dealer",
            AutoSize = EditorAutoSizeOption.TextChanges,
            FontSize = 14,
            TextColor = Ui.Ink,
            BackgroundColor = Colors.White,
            MinimumHeightRequest = 80
        };
        Add(Ui.Card(key, padding: 6));
        Add(Ui.Primary("Activate", async (_, _) =>
        {
            var error = Licence.Activate(key.Text ?? "");
            if (error != null) { await Info(error); return; }
            await Info($"Thank you! {Licence.StatusText}.");
            if (Shell.Current is AppShell shell) shell.BuildMenu();
            Stack.Children.Clear();
            Build();
        }));

        if (Auth.IsAdmin)
        {
            Add(Ui.H2("Dealer contact shown here"));
            Add(Ui.Small("For the dealer: change the contact details shown to this client (needs the dealer setup code)."));
            Add(Ui.Secondary("Change dealer contact", async (_, _) => await Go(new FormPage("Dealer contact", f =>
            {
                f.Password("code", "Dealer setup code");
                f.Text("name", "Dealer name", value: Licence.DealerName);
                f.Text("phone", "Phone / WhatsApp", keyboard: Keyboard.Telephone, value: Licence.DealerPhone);
                f.Text("email", "Email", keyboard: Keyboard.Email, value: Licence.DealerEmail);
            }, "Save", f =>
            {
                if (!Licence.CheckDealerCode(f.Get("code"))) return "Wrong dealer setup code.";
                AppSettings.Save(new Dictionary<string, string>
                {
                    ["DealerName"] = f.Get("name").Length > 0 ? f.Get("name") : Licence.DefaultDealerName,
                    ["DealerPhone"] = f.Get("phone"),
                    ["DealerEmail"] = f.Get("email")
                });
                return null;
            }))));
        }
    }
}
