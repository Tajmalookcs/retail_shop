using Microsoft.EntityFrameworkCore;
using Shop.App.Data;
using Shop.App.Data.Sync;
using Shop.App.UI;
using Shop.Data.Sync;

namespace Shop.App.Pages;

/// <summary>Backup & Sync (Admin): Google Drive sync status and switches, devices of the shop, and "Backup now".</summary>
public class BackupPage : BasePage
{
    public BackupPage() : base("Backup & Sync") { }

    private string? _busy;            // "Signing in…" while something runs
    private ShopOnDrive? _joinOffer;  // another shop found on Drive: confirm before replacing this device's data

    // The status (last synced, waiting to send) is redrawn after every sync round.
    protected override bool RefreshAfterSync(bool dataArrived) => _busy == null;

    protected override void Build()
    {
        Add(Ui.H1("Backup & Sync"));

        if (!SyncService.IsConfigured)
        {
            Add(Ui.H2("Google Drive sync"));
            Add(Ui.Card(Ui.Small("Google sign-in is not set up in this app version yet. The developer adds it once; after that the PC and phone can share one shop.")));
        }
        else if (_busy != null) BusyCard();
        else if (_joinOffer != null) JoinOfferCard(_joinOffer);
        else if (SyncService.Enabled) StatusCards();
        else TurnOnCard();

        BackupSection();
    }

    // ------------------------------------------------------------------ cards

    private void BusyCard()
    {
        var row = new HorizontalStackLayout { Spacing = 12 };
        row.Add(new ActivityIndicator { IsRunning = true, Color = Ui.Accent, WidthRequest = 24, HeightRequest = 24 });
        row.Add(new Label { Text = _busy, FontSize = 14, TextColor = Ui.Ink, VerticalOptions = LayoutOptions.Center });
        Add(Ui.Card(row));
    }

    private void TurnOnCard()
    {
        var stack = new VerticalStackLayout { Spacing = 8 };
        stack.Add(Ui.H2("Google Drive sync"));
        stack.Add(Ui.Small("Share this shop's products, stock, bills, customers and money between the PC and the phone. " +
                           "Sign in with the shop owner's Gmail on every device. Changes reach the other devices in about 1–2 minutes."));
        if (SyncService.SignedIn && SyncService.Account.Length > 0)
        {
            stack.Add(Ui.Small($"Signed in as {SyncService.Account}"));
            stack.Add(Ui.Primary("Turn on sync", async (_, _) => await TurnOnAsync()));
            stack.Add(Ui.Secondary("Use another Google account", async (_, _) =>
            {
                SyncService.SignOut();
                await TurnOnAsync();
            }));
        }
        else
        {
            stack.Add(Ui.Primary("Sign in with Google and turn on sync", async (_, _) => await TurnOnAsync()));
        }
        Add(Ui.Card(stack));
    }

    private void StatusCards()
    {
        var problem = SyncService.LastError;
        var head = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) } };
        var title = Ui.H2("Google Drive sync");
        title.Margin = new Thickness(0);
        head.Add(title, 0, 0);
        head.Add(problem.Length > 0 ? Ui.Badge("Problem", true) : Ui.Badge("● On", Color.FromArgb("#D5F3EA"), Ui.Good), 1, 0);

        var stack = new VerticalStackLayout { Spacing = 6 };
        stack.Add(head);
        stack.Add(Line("Account", SyncService.Account));
        stack.Add(Line("Last synced", SyncService.Running ? "now…" : SyncService.Ago(SyncService.LastSuccessUtc)));
        var pending = SyncService.Pending;
        stack.Add(Line("Waiting to send", $"{pending} change{(pending == 1 ? "" : "s")}"));
        if (problem.Length > 0)
            stack.Add(Ui.Card(new Label { Text = problem, FontSize = 13, TextColor = Ui.WarnInk }, Ui.WarnBg, new Thickness(12, 8)));
        stack.Add(Ui.Secondary("Check now", async (_, _) =>
        {
            _busy = "Syncing…";
            Redraw();
            await SyncService.RunOnceAsync();
            _busy = null;
            Redraw();
        }));
        if (problem.Contains("sign in", StringComparison.OrdinalIgnoreCase))
            stack.Add(Ui.Primary("Sign in with Google again", async (_, _) => await RunAsync("Opening Google sign-in…", async () =>
            {
                await SyncService.SignInAsync();
                await SyncService.RunOnceAsync();
            })));
        if (problem.Contains("removed or replaced", StringComparison.OrdinalIgnoreCase))
            stack.Add(Ui.Primary("Set up sync again", async (_, _) =>
            {
                SyncService.TurnOff();
                await TurnOnAsync();
            }));
        Add(Ui.Card(stack));

        // Devices (read from Drive after the screen is shown).
        Add(Ui.H2("Devices in this shop"));
        var devices = new VerticalStackLayout { Spacing = 6 };
        devices.Add(Ui.Small("Loading…"));
        Add(Ui.Card(devices));
        _ = LoadDevicesAsync(devices);

        var off = new VerticalStackLayout { Spacing = 8 };
        off.Add(Ui.H2("Turn off sync"));
        off.Add(Ui.Small("This device keeps its data but stops sending and receiving. Turning it on again later sends what was changed meanwhile."));
        off.Add(Ui.Secondary("Turn off on this device", async (_, _) =>
        {
            if (!await DisplayAlert("Turn off sync", "Stop syncing on this device?", "Turn off", "Cancel")) return;
            SyncService.TurnOff();
            Redraw();
        }));
        Add(Ui.Card(off));
    }

    private void JoinOfferCard(ShopOnDrive shop)
    {
        var stack = new VerticalStackLayout { Spacing = 8 };
        stack.Add(Ui.H2("Google Drive sync"));
        stack.Add(Ui.Small($"Signed in as {SyncService.Account}"));
        stack.Add(Line("Shop on Google Drive", shop.Info.ShopName));
        stack.Add(Line("This device's bills will start with", SyncService.PreviewPrefix(shop) + "-"));

        int products, bills;
        using (var db = Db.Open())
        {
            products = db.Products.Count();
            bills = db.Sales.Count();
        }
        var warning = $"This device already has its own data ({AppSettings.ShopName}: {products} product{(products == 1 ? "" : "s")}, {bills} bill{(bills == 1 ? "" : "s")}).\n" +
                      $"To join {shop.Info.ShopName}, this data will be replaced. A backup is saved first ({DataReset.BackupFolder}).";
        stack.Add(Ui.Card(new Label { Text = warning, FontSize = 13, TextColor = Ui.WarnInk }, Ui.WarnBg, new Thickness(12, 10)));
        stack.Add(Ui.Primary($"Back up and join {shop.Info.ShopName}", async (_, _) =>
        {
            string? backup = null;
            var ok = await RunAsync($"Downloading {shop.Info.ShopName}…", async () => backup = await SyncService.JoinAsync(shop));
            if (!ok) return;
            _joinOffer = null;
            await DisplayAlert("Joined", $"This device now belongs to {shop.Info.ShopName}." +
                                         (backup != null ? $"\n\nBackup of the old data: {backup}" : "") +
                                         "\n\nPlease log in with your usual username and password.", "OK");
            LoginPage.LogoutToLogin();
        }));
        stack.Add(Ui.Secondary("Cancel", (_, _) =>
        {
            _joinOffer = null;
            Redraw();
        }));
        Add(Ui.Card(stack));
    }

    private void BackupSection()
    {
        Add(Ui.H2("Backup"));
        var file = new FileInfo(Db.FilePath);
        Add(Ui.Row(new RowData("Data on this device", Db.FilePath, file.Exists ? $"{file.Length / 1024.0:0} KB" : "")));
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

    // ------------------------------------------------------------------ actions

    /// <summary>Sign in if needed, then: start the shop (empty Drive), turn on again (same shop), or offer to join.</summary>
    private async Task TurnOnAsync()
    {
        ShopOnDrive? shop = null;
        var ok = await RunAsync("Opening Google sign-in…", async () =>
        {
            if (!SyncService.SignedIn) await SyncService.SignInAsync();
            _busy = "Looking for your shop on Google Drive…";
            Redraw();
            shop = await SyncService.FindShopAsync();
        });
        if (!ok) return;

        if (shop == null)
        {
            if (!await DisplayAlert("Start sync",
                    $"There is no shop on {SyncService.Account} yet.\n\nThis device becomes the shop \"{AppSettings.ShopName}\" and uploads its data. " +
                    "The shop's other devices then join it with the same Google account.", "Start", "Cancel"))
                return;
            if (await RunAsync("Uploading this device's data…", SyncService.CreateShopAsync))
                await Info("Sync is on.\n\nOn the other device: first start → \"Join an existing shop\", or Backup & Sync → Sign in with the same Google account.");
        }
        else if (shop.Info.ShopId == SyncService.LocalShopId)
        {
            SyncService.Resume();
            Redraw();
        }
        else if (!SyncService.LocalHasData())
        {
            if (await RunAsync($"Downloading {shop.Info.ShopName}…", async () => await SyncService.JoinAsync(shop)))
            {
                await Info($"This device now belongs to {shop.Info.ShopName}. Please log in.");
                LoginPage.LogoutToLogin();
            }
        }
        else
        {
            _joinOffer = shop;
            Redraw();
        }
    }

    /// <summary>Runs a step with a busy message; shows the error and returns false if it failed.</summary>
    private async Task<bool> RunAsync(string message, Func<Task> work)
    {
        _busy = message;
        Redraw();
        try
        {
            await work();
            return true;
        }
        catch (Exception ex)
        {
            if (ex is not (SyncSignInException or SyncRemoteException)) Log.Error("Backup & Sync", ex);
            await Info(ex.Message);
            return false;
        }
        finally
        {
            _busy = null;
            Redraw();
        }
    }

    private async Task LoadDevicesAsync(VerticalStackLayout into)
    {
        try
        {
            var shop = await SyncService.FindShopAsync();
            into.Children.Clear();
            if (shop == null || shop.Devices.Count == 0)
            {
                into.Add(Ui.Small("No devices listed yet."));
                return;
            }
            foreach (var d in shop.Devices.OrderBy(d => d.Prefix))
            {
                var me = d.DeviceId == Db.DeviceId ? " (this device)" : "";
                into.Add(Line(d.Name + me, $"{d.Prefix} · {SyncService.Ago(d.LastSeenUtc)}"));
            }
        }
        catch (Exception ex)
        {
            into.Children.Clear();
            into.Add(Ui.Small("Could not load the device list: " + ex.Message));
        }
    }

    private static View Line(string left, string right)
    {
        var g = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 10 };
        g.Add(new Label { Text = left, FontSize = 13, TextColor = Ui.Muted, VerticalOptions = LayoutOptions.Center }, 0, 0);
        g.Add(new Label { Text = right, FontSize = 14, TextColor = Ui.Ink, HorizontalTextAlignment = TextAlignment.End, VerticalOptions = LayoutOptions.Center }, 1, 0);
        return g;
    }
}
