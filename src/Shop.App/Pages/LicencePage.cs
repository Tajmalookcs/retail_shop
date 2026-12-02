using Shop.App.Data;
using Shop.App.UI;

namespace Shop.App.Pages;

/// <summary>Settings → Licence: trial / registration status, Installation ID, developer contact, enter key.</summary>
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
        Add(Ui.Small("Send this ID to the developer to get a licence key."));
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

        if (Licence.TrialExtendedUntil is DateOnly ext && Licence.State == LicenceState.Trial)
            Add(Ui.Small($"Trial extended by the developer until {ext:d MMM yyyy}."));

        Add(Ui.H2("Developer"));
        Add(Ui.Card(new VerticalStackLayout
        {
            Spacing = 4,
            Children =
            {
                Ui.Body(Licence.DeveloperName),
                Ui.Small(string.Join(" · ", new[] { Licence.DeveloperPhone, Licence.DeveloperEmail }.Where(x => x.Length > 0)))
            }
        }));
        var phoneDigits = new string(Licence.DeveloperPhone.Where(char.IsDigit).ToArray());
        if (phoneDigits.Length >= 10)
        {
            var wa = phoneDigits.StartsWith('0') ? "92" + phoneDigits[1..] : phoneDigits;
            Add(Ui.Secondary("Message the developer on WhatsApp", async (_, _) =>
            {
                var text = Uri.EscapeDataString($"Please register my software. Shop: {AppSettings.ShopName}. Installation ID: {Licence.InstallIdText}");
                await Launcher.Default.OpenAsync($"https://wa.me/{wa}?text={text}");
            }));
        }

        Add(Ui.H2("Enter licence key"));
        var key = new Editor
        {
            Placeholder = "Paste the licence key (or trial extension key) from the developer",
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

        Add(Ui.Secondary("Developer: change contact shown here", async (_, _) => await Go(DeveloperForms.ContactForm())));
    }
}
