using Shop.App.Data;
using Shop.App.UI;

namespace Shop.App.Pages;

/// <summary>
/// Developer tools: asks for the developer code first, then shows business details,
/// FBR settings, developer contact and "Reset all data".
/// </summary>
public class DeveloperToolsPage : BasePage
{
    private bool _unlocked;

    public DeveloperToolsPage() : base("Developer tools") { }

    protected override void Build()
    {
        Add(Ui.H1("Developer tools"));
        if (!_unlocked)
        {
            Add(Ui.Small("Only for the software developer."));
            var code = Ui.Input("Developer code");
            code.IsPassword = true;
            Add(Ui.Field("Developer code", code));
            var error = new Label { FontSize = 13, TextColor = Ui.Danger, IsVisible = false };
            Add(error);
            void Open()
            {
                if (!Licence.CheckDeveloperCode(code.Text ?? ""))
                {
                    error.Text = "Wrong developer code.";
                    error.IsVisible = true;
                    return;
                }
                _unlocked = true;
                Log.Info("Developer tools opened");
                ClearPage();
                Build();
            }
            code.Completed += (_, _) => Open();
            Add(Ui.Primary("Open", (_, _) => Open()));
            return;
        }

        Add(Ui.Row(new RowData("Business details", "Shop name, owner, address, NTN, STRN", "›"), () => Go(DeveloperForms.BusinessForm())));
        Add(Ui.Row(new RowData("FBR settings", AppSettings.FbrOn ? $"On ({AppSettings.FbrEnvironment})" : "Sandbox / production tokens", "›"), () => Go(DeveloperForms.FbrForm())));
        Add(Ui.Row(new RowData("Developer contact", Licence.DeveloperContact, "›"), () => Go(DeveloperForms.ContactForm())));
        Add(Ui.Row(new RowData("Reset all data", "Backup first, then start fresh", "›", "Danger", Warn: true), () => Go(new ResetDataPage())));
    }
}

/// <summary>Developer: wipe all data after an automatic backup; the app then opens first-start setup.</summary>
public class ResetDataPage : BasePage
{
    public ResetDataPage() : base("Reset all data") { }

    protected override void Build()
    {
        Add(Ui.H1("Reset all data"));
        Add(Ui.Card(new Label
        {
            Text = "This deletes all products, sales, customers, stock, money entries, users and settings on this device. " +
                   "A backup is saved first. The app then opens the first-start setup.",
            FontSize = 13, TextColor = Ui.WarnInk
        }, Ui.WarnBg, 10));

        var keep = new Switch { IsToggled = true, OnColor = Ui.Brand, VerticalOptions = LayoutOptions.Center };
        Add(SwitchRow("Keep licence key", "The registration stays after the reset.", keep));
        var restart = new Switch { IsToggled = false, OnColor = Ui.Brand, VerticalOptions = LayoutOptions.Center };
        Add(SwitchRow("Restart 15-day trial", "Off: the trial continues from its first day.", restart));

        var confirm = Ui.Input("RESET");
        Add(Ui.Field("Type RESET to confirm", confirm));
        var error = new Label { FontSize = 13, TextColor = Ui.Danger, IsVisible = false };
        Add(error);

        var go = Ui.Primary("Back up and reset", (_, _) => { });
        go.BackgroundColor = Ui.Danger;
        go.TextColor = Ui.OnDark;
        go.Clicked += async (_, _) =>
        {
            error.IsVisible = false;
            if ((confirm.Text ?? "").Trim() != "RESET")
            {
                error.Text = "Type RESET (capital letters) to confirm.";
                error.IsVisible = true;
                return;
            }
            if (!await DisplayAlert(Title, "Delete all data on this device? A backup is saved first.", "Reset", "Cancel")) return;

            string backup;
            try
            {
                go.IsEnabled = false;
                backup = DataReset.Run(keep.IsToggled, restart.IsToggled);
            }
            catch (Exception ex)
            {
                Log.Error("Reset all data", ex);
                go.IsEnabled = true;
                error.Text = "Reset stopped: " + ex.Message;
                error.IsVisible = true;
                return;
            }

            await DisplayAlert(Title, $"All data was reset.\n\nBackup saved:\n{backup}", "OK");
#if !WINDOWS
            // Phone: the backup is inside the app; offer to save it somewhere else.
            try
            {
                await Share.Default.RequestAsync(new ShareFileRequest { Title = "Save backup", File = new ShareFile(backup) });
            }
            catch (Exception ex) { Log.Error("Share reset backup", ex); }
#endif
            var window = Application.Current?.Windows.FirstOrDefault();
            if (window != null) window.Page = new LoginPage();
        };
        Add(go);
    }

    private static View SwitchRow(string title, string sub, Switch sw)
    {
        var left = new VerticalStackLayout { Spacing = 0, VerticalOptions = LayoutOptions.Center };
        left.Add(new Label { Text = title, FontSize = 14, FontAttributes = FontAttributes.Bold, TextColor = Ui.Ink });
        left.Add(Ui.Small(sub));
        var g = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 10 };
        g.Add(left, 0, 0);
        g.Add(sw, 1, 0);
        return Ui.Card(g, null, new Thickness(12, 6));
    }
}
