using Microsoft.EntityFrameworkCore;
using Shop.App.Data;
using Shop.App.Export;
using Shop.App.UI;

namespace Shop.App.Pages;

public class SettingsPage : BasePage
{
    public SettingsPage() : base("Settings") { }

    private static Entry Box(string placeholder, string value, Keyboard? keyboard = null)
    {
        var e = Ui.Input(placeholder, keyboard);
        e.Text = value;
        return e;
    }

    private static Picker Pick(string title, IEnumerable<string> items, int selected)
    {
        var p = new Picker { Title = title, TextColor = Ui.Ink, BackgroundColor = Colors.White };
        foreach (var i in items) p.Items.Add(i);
        p.SelectedIndex = Math.Max(0, Math.Min(selected, p.Items.Count - 1));
        return p;
    }

    protected override void Build()
    {
        Add(Ui.H1("Settings"));

        Add(Ui.H2("Shop"));
        var name = Box("Shop name", AppSettings.ShopName);
        Add(Ui.Field("Shop name", name));
        var logoRow = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
        logoRow.Add(Ui.Logo(56, onDark: false), 0, 0);
        logoRow.Add(new VerticalStackLayout
        {
            VerticalOptions = LayoutOptions.Center,
            Children = { Ui.Body("Logo"), Ui.Small("Made from your shop name. Your own image can be added later.") }
        }, 1, 0);
        Add(Ui.Card(logoRow));

        Add(Ui.H2("Business details"));
        var address = Box("Shop address", AppSettings.Address);
        Add(Ui.Field("Address", address));
        var phone = Box("Phone", AppSettings.Phone, Keyboard.Telephone);
        Add(Ui.Field("Phone", phone));
        var ntn = Box("7 or 13 digits", AppSettings.Ntn, Keyboard.Numeric);
        Add(Ui.Field("NTN or CNIC", ntn));
        var strn = Box("Sales tax registration no.", AppSettings.Strn, Keyboard.Numeric);
        Add(Ui.Field("STRN", strn));
        var province = Pick("Province", FbrLists.Provinces, Array.IndexOf(FbrLists.Provinces, AppSettings.Province));
        Add(Ui.Field("Province", province));

        Add(Ui.H2("FBR"));
        var env = Pick("Send invoices to", new[] { "Sandbox", "Production" }, AppSettings.FbrEnvironment == "Production" ? 1 : 0);
        Add(Ui.Field("Send invoices to", env));
        var sandbox = Box("Paste sandbox token", AppSettings.SandboxToken);
        sandbox.IsPassword = true;
        Add(Ui.Field("Sandbox token", sandbox));
        var production = Box("Paste production token", AppSettings.ProductionToken);
        production.IsPassword = true;
        Add(Ui.Field("Production token", production));
        Add(Ui.Small("Invoices are reported to FBR when a token is entered for the selected option."));

        Add(Ui.H2("Counters"));
        var mode = Pick("Counter setup", new[] { "One counter", "Multiple counters" }, AppSettings.MultiCounter ? 1 : 0);
        Add(Ui.Field("Counter setup", mode));
        var counter = Box("e.g. Main Counter, Counter 2", AppSettings.CounterName);
        Add(Ui.Field("This device's counter name", counter));
        var code = Box("e.g. C1, C2, A1", AppSettings.CounterCode);
        Add(Ui.Field("Invoice prefix for this device", code));
        var main = Pick("Role", new[] { "Main Counter (sees everything)", "Other counter (billing only)" }, AppSettings.IsMainCounter ? 0 : 1);
        Add(Ui.Field("This device is", main));
        Add(Ui.Small("One counter: menu shows \"Sale (POS)\". Multiple counters: one Main Counter, others named by you. Only the Main Counter sees cash, bank, profit and reports."));

        Add(Ui.H2("Receipt printer"));
        var printerLabel = Ui.Small(ReceiptPrinter.IsSet ? $"Chosen: {AppSettings.PrinterName}" : "No printer chosen. Print opens the receipt as a PDF.");
        Add(printerLabel);
        Add(Ui.Small(ReceiptPrinter.Hint));
        Add(Ui.TwoCol(
            Ui.Secondary("Choose printer", async (_, _) =>
            {
                try
                {
                    var list = await ReceiptPrinter.ListAsync();
                    if (list.Count == 0) { await Info("No receipt printers found. " + ReceiptPrinter.Hint); return; }
                    var names = list.Select(p => p.Name).Append("(no printer)").ToArray();
                    var pick = await DisplayActionSheet("Receipt printer", "Cancel", null, names);
                    if (pick == null || pick == "Cancel") return;
                    var chosen = list.FirstOrDefault(p => p.Name == pick);
                    AppSettings.Save(new Dictionary<string, string>
                    {
                        ["PrinterId"] = chosen?.Id ?? "",
                        ["PrinterName"] = chosen?.Name ?? ""
                    });
                    printerLabel.Text = chosen != null ? $"Chosen: {chosen.Name}" : "No printer chosen. Print opens the receipt as a PDF.";
                }
                catch (Exception ex) { await Info(ex.Message); }
            }),
            Ui.Secondary("Test print", async (_, _) =>
            {
                try { await ReceiptPrinter.PrintAsync(EscPos.TestPage(AppSettings.PaperWidth)); }
                catch (Exception ex) { await Info("Test print failed: " + ex.Message); }
            })));
        var paper = Pick("Paper width", new[] { "80 mm (most common)", "58 mm (small)" }, AppSettings.PaperWidth == 58 ? 1 : 0);
        Add(Ui.Field("Paper width", paper));
        var autoPrint = Pick("Print after each sale", new[] { "No – I press Print", "Yes – print automatically" }, AppSettings.PrintAfterSale ? 1 : 0);
        Add(Ui.Field("Print after each sale", autoPrint));

        Add(Ui.H2("Receipt"));
        var footer = Box("Receipt footer", AppSettings.ReceiptFooter);
        Add(Ui.Field("Receipt footer", footer));

        Add(Ui.Primary("Save settings", async (_, _) =>
        {
            var prefix = (code.Text ?? "").Trim().ToUpperInvariant();
            if (prefix.Length == 0 || prefix.Any(ch => !char.IsLetterOrDigit(ch)))
            {
                await Info("Invoice prefix must be letters and numbers only, e.g. C1.");
                return;
            }
            AppSettings.Save(new Dictionary<string, string>
            {
                ["ShopName"] = string.IsNullOrWhiteSpace(name.Text) ? AppSettings.ShopName : name.Text.Trim(),
                ["Address"] = address.Text?.Trim() ?? "",
                ["Phone"] = phone.Text?.Trim() ?? "",
                ["Ntn"] = ntn.Text?.Trim() ?? "",
                ["Strn"] = strn.Text?.Trim() ?? "",
                ["Province"] = province.SelectedItem as string ?? "Punjab",
                ["FbrEnvironment"] = env.SelectedIndex == 1 ? "Production" : "Sandbox",
                ["SandboxToken"] = sandbox.Text?.Trim() ?? "",
                ["ProductionToken"] = production.Text?.Trim() ?? "",
                ["MultiCounter"] = mode.SelectedIndex == 1 ? "1" : "0",
                ["CounterName"] = string.IsNullOrWhiteSpace(counter.Text) ? "Main Counter" : counter.Text.Trim(),
                ["CounterCode"] = prefix,
                ["IsMainCounter"] = mode.SelectedIndex == 0 || main.SelectedIndex == 0 ? "1" : "0",
                ["ReceiptFooter"] = footer.Text ?? "",
                ["PaperWidth"] = paper.SelectedIndex == 1 ? "58" : "80",
                ["PrintAfterSale"] = autoPrint.SelectedIndex == 1 ? "1" : "0"
            });

            var shell = (AppShell)Shell.Current;
            await Info("Settings saved.");
            if (AppSettings.IsMainCounter) shell.BuildMenu();
            else await shell.OpenAsync("sale");
        }));

        if (ShopService.Products().Count == 0)
        {
            Add(Ui.H2("Getting started"));
            Add(Ui.Small("Want to try the app first? This adds 8 sample products, 2 customers, 2 suppliers and JazzCash / Easypaisa. You can edit or delete them later."));
            Add(Ui.Secondary("Add sample products", async (_, _) =>
            {
                SampleData.Add();
                await Info("Sample products, customers and suppliers added.");
                Stack.Children.Clear();
                Build();
            }));
        }
    }
}

public class BackupPage : BasePage
{
    public BackupPage() : base("Backup & Sync") { }

    protected override void Build()
    {
        Add(Ui.H1("Backup & Sync"));

        var file = new FileInfo(Db.FilePath);
        Add(Ui.Row(new RowData("Data on this device", Db.FilePath, file.Exists ? $"{file.Length / 1024.0:0} KB" : "")));
        Add(Ui.Row(new RowData("Google Drive sync", "Added in step 5", "")));

        Add(Ui.H2("Backup"));
        Add(Ui.Small("Makes a copy of all your data. Save it on a USB drive, in Google Drive, or send it to yourself on WhatsApp."));
        Add(Ui.Primary("Backup now", async (_, _) =>
        {
            try
            {
                // Make sure everything is written into the main file before copying.
                using (var db = Db.Open())
                    db.Database.ExecuteSqlRaw("PRAGMA wal_checkpoint(TRUNCATE);");

                var name = $"RetailShop-backup-{DateTime.Now:yyyy-MM-dd-HHmm}.db";
                var copy = Path.Combine(FileSystem.CacheDirectory, name);
                File.Copy(Db.FilePath, copy, overwrite: true);
                await Share.Default.RequestAsync(new ShareFileRequest
                {
                    Title = "Save backup",
                    File = new ShareFile(copy)
                });
            }
            catch (Exception ex)
            {
                await Info("Backup failed: " + ex.Message);
            }
        }));
    }
}
