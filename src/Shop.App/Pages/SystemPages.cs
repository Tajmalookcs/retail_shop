using Shop.App.Preview;

namespace Shop.App.Pages;

public class SettingsPage : BasePage
{
    public SettingsPage() : base("Settings") { }

    protected override void Build()
    {
        Add(Ui.H1("Settings"));

        Add(Ui.H2("Shop"));
        var name = Ui.Input("Shop name");
        name.Text = Store.ShopName;
        Add(Ui.Field("Shop name", name));
        var logoRow = new HorizontalStackLayout { Spacing = 12 };
        logoRow.Add(Ui.Logo(56, onDark: false));
        logoRow.Add(new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Children = { Ui.Body("Logo (mock)"), Ui.Small("Your own image can be chosen in the full version") }
        });
        Add(Ui.Card(logoRow));

        Add(Ui.H2("Business details"));
        var ntn = Ui.Input("7 or 13 digits", Keyboard.Numeric);
        ntn.Text = Store.Ntn;
        Add(Ui.Field("NTN or CNIC", ntn));
        var strn = Ui.Input("Sales tax registration no.", Keyboard.Numeric);
        strn.Text = Store.Strn;
        Add(Ui.Field("STRN", strn));
        var province = new Picker { Title = "Province", TextColor = Ui.Ink, BackgroundColor = Colors.White };
        foreach (var p in FbrInfo.Provinces) province.Items.Add(p);
        province.SelectedIndex = Math.Max(0, Array.IndexOf(FbrInfo.Provinces, Store.Province));
        Add(Ui.Field("Province", province));
        var address = Ui.Input("Shop address");
        address.Text = Store.Address;
        Add(Ui.Field("Address", address));
        var phone = Ui.Input("Phone", Keyboard.Telephone);
        phone.Text = Store.Phone;
        Add(Ui.Field("Phone", phone));

        Add(Ui.H2("FBR"));
        var env = new Picker { Title = "Send invoices to", TextColor = Ui.Ink, BackgroundColor = Colors.White };
        env.Items.Add("Sandbox");
        env.Items.Add("Production");
        env.SelectedIndex = Store.FbrEnvironment == "Production" ? 1 : 0;
        Add(Ui.Field("Send invoices to", env));
        var sandbox = Ui.Input("Paste sandbox token");
        sandbox.IsPassword = true;
        sandbox.Text = Store.SandboxToken;
        Add(Ui.Field("Sandbox token", sandbox));
        var production = Ui.Input("Paste production token");
        production.IsPassword = true;
        production.Text = Store.ProductionToken;
        Add(Ui.Field("Production token", production));
        Add(Ui.Small("Invoices are reported to FBR when a token is entered for the selected option. " +
                     "In this preview no data is actually sent; a sample FBR invoice number is shown."));

        Add(Ui.H2("Counters"));
        var mode = new Picker { Title = "Counter setup", TextColor = Ui.Ink, BackgroundColor = Colors.White };
        mode.Items.Add("One counter");
        mode.Items.Add("Multiple counters");
        mode.SelectedIndex = Store.MultiCounter ? 1 : 0;
        Add(Ui.Field("Counter setup", mode));

        var counter = Ui.Input("e.g. Main Counter, Counter 2");
        counter.Text = Store.CounterName;
        Add(Ui.Field("This device's counter name", counter));

        var main = new Picker { Title = "Role", TextColor = Ui.Ink, BackgroundColor = Colors.White };
        main.Items.Add("Main Counter (sees everything)");
        main.Items.Add("Other counter (billing only)");
        main.SelectedIndex = Store.IsMainCounter ? 0 : 1;
        Add(Ui.Field("This device is", main));
        Add(Ui.Small("One counter: menu shows \"Sale (POS)\". Multiple counters: one Main Counter, others named by you. Only the Main Counter sees cash, bank, profit and reports."));

        Add(Ui.H2("Receipt"));
        var footer = Ui.Input("Receipt footer");
        footer.Text = Store.ReceiptFooter;
        Add(Ui.Field("Receipt footer", footer));
        Add(Ui.Row(new RowData("Printer", "Bluetooth thermal printer (full version)", "›")));

        Add(Ui.Primary("Save settings", async (_, _) =>
        {
            Store.ShopName = string.IsNullOrWhiteSpace(name.Text) ? Store.ShopName : name.Text.Trim();
            Store.MultiCounter = mode.SelectedIndex == 1;
            Store.CounterName = string.IsNullOrWhiteSpace(counter.Text) ? "Main Counter" : counter.Text.Trim();
            Store.IsMainCounter = !Store.MultiCounter || main.SelectedIndex == 0;
            Store.ReceiptFooter = footer.Text ?? "";
            Store.Ntn = ntn.Text?.Trim() ?? "";
            Store.Strn = strn.Text?.Trim() ?? "";
            Store.Province = province.SelectedItem as string ?? Store.Province;
            Store.Address = address.Text?.Trim() ?? "";
            Store.Phone = phone.Text?.Trim() ?? "";
            Store.FbrEnvironment = env.SelectedIndex == 1 ? "Production" : "Sandbox";
            Store.SandboxToken = sandbox.Text?.Trim() ?? "";
            Store.ProductionToken = production.Text?.Trim() ?? "";

            var shell = (AppShell)Shell.Current;
            await Info("Settings saved (preview).");
            if (Store.IsMainCounter)
                shell.BuildMenu();
            else
                await shell.OpenAsync("sale");
        }));
        Add(Ui.Small("Tip: choose \"Multiple counters\" + \"Other counter\" to preview what a cashier counter sees. Come back here to switch to Main Counter again."));
        Add(Ui.PreviewNote());
    }
}

public class BackupPage : BasePage
{
    public BackupPage() : base("Backup & Sync") { }

    protected override void Build()
    {
        Add(Ui.H1("Backup & Sync"));
        Add(Ui.Row(new RowData("Google Drive", "Not connected (preview)", "", "Off", true), () => Info("Google sign-in comes in the full version.")));
        Add(Ui.Row(new RowData("Automatic sync", "Runs by itself when internet is available", "", "On", false)));
        Add(Ui.Row(new RowData("Last sync", "—", "")));
        Add(Ui.Row(new RowData("Devices", "This phone (A1) · Shop PC (C1)", "")));
        Add(Ui.H2("Backup"));
        Add(Ui.Secondary("Backup now", async (_, _) => await Info("A backup copy would be uploaded to Google Drive. (Preview)")));
        Add(Ui.Secondary("Restore from backup", async (_, _) => await Info("You would choose a backup to restore. (Preview)")));
        Add(Ui.PreviewNote());
    }
}
