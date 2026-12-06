using Shop.App.Data;
using Shop.App.Data.Sync;
using Shop.App.UI;
using Shop.Data.Sync;

namespace Shop.App.Pages;

/// <summary>
/// First start → "Join an existing shop": sign in with the shop's Google account, see the shop that was found,
/// then download it. Afterwards the usual username and password work on this device too.
/// </summary>
public class JoinShopPage : ContentPage
{
    private ShopOnDrive? _shop;
    private bool _searched;
    private string? _busy;
    private string? _error;

    public JoinShopPage()
    {
        BackgroundColor = Ui.Bg;
        Shell.SetNavBarIsVisible(this, false);
        Build();
    }

    private void Build()
    {
        var stack = new VerticalStackLayout { Spacing = 14, Padding = new Thickness(18), MaximumWidthRequest = 460 };

        // Pill bar with back
        var bar = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 10, Padding = new Thickness(8, 6) };
        var back = new Border
        {
            WidthRequest = 36, HeightRequest = 36, StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
            BackgroundColor = Color.FromRgba(255, 255, 255, 0.6),
            Content = Ui.Icon(Ui.Glyph.Back, 19)
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += (_, _) => GoTo(new LoginPage());
        back.GestureRecognizers.Add(tap);
        bar.Add(back, 0, 0);
        bar.Add(new Label { Text = "Join an existing shop", FontFamily = Ui.FontStrong, FontSize = 15, TextColor = Ui.Ink, VerticalOptions = LayoutOptions.Center }, 1, 0);
        stack.Add(Ui.Card(bar, null, new Thickness(0)));

        if (!SyncService.IsConfigured)
        {
            stack.Add(Ui.Card(Ui.Small("Google sign-in is not set up in this app version yet, so this device can't join a shop. " +
                                       "Go back and start a new shop, or contact the developer.")));
            Show(stack);
            return;
        }

        // Step 1: Google account
        var step1 = new VerticalStackLayout { Spacing = 8 };
        step1.Add(Ui.H2("Step 1 · Google account"));
        step1.Add(Ui.Small("Use the same Gmail that is signed in on the shop's other device (Backup & Sync)."));
        if (SyncService.SignedIn && SyncService.Account.Length > 0)
        {
            step1.Add(Ui.Body($"Signed in as {SyncService.Account}"));
            step1.Add(Ui.Secondary("Use another Google account", async (_, _) =>
            {
                SyncService.SignOut();
                _shop = null;
                _searched = false;
                await SignInAndFindAsync();
            }));
        }
        else
        {
            step1.Add(Ui.Secondary("Sign in with Google", async (_, _) => await SignInAndFindAsync()));
        }
        stack.Add(Ui.Card(step1));

        if (_busy != null)
        {
            var row = new HorizontalStackLayout { Spacing = 12 };
            row.Add(new ActivityIndicator { IsRunning = true, Color = Ui.Accent, WidthRequest = 24, HeightRequest = 24 });
            row.Add(new Label { Text = _busy, FontSize = 14, TextColor = Ui.Ink, VerticalOptions = LayoutOptions.Center });
            stack.Add(Ui.Card(row));
        }
        else if (_shop != null)
        {
            // Step 2: shop found
            var step2 = new VerticalStackLayout { Spacing = 8 };
            step2.Add(Ui.H2("Step 2 · Shop found"));
            step2.Add(Line("Shop", _shop.Info.ShopName));
            step2.Add(Line("Devices", _shop.Devices.Count == 0 ? "–" : string.Join(", ", _shop.Devices.Select(d => d.Name))));
            step2.Add(Line("This device", $"bills {SyncService.PreviewPrefix(_shop)}-…"));
            step2.Add(Ui.Primary("Download and open", async (_, _) => await JoinAsync()));
            stack.Add(Ui.Card(step2));
            stack.Add(Ui.Small("Then log in with your usual username and password."));
        }
        else if (_searched)
        {
            stack.Add(Ui.Card(Ui.Small($"No shop found on {SyncService.Account}. Sign in with the Google account used on the shop's other device, " +
                                       "or go back and start a new shop.")));
        }

        if (_error != null)
            stack.Add(Ui.Card(new Label { Text = _error, FontSize = 13, TextColor = Ui.WarnInk }, Ui.WarnBg, new Thickness(12, 10)));

        Show(stack);
    }

    private void Show(VerticalStackLayout stack)
    {
        stack.HorizontalOptions = LayoutOptions.Center;
        stack.Margin = new Thickness(0, 20);
        var area = new Grid { Background = Ui.Glow() };
        area.Add(new ScrollView { Content = stack });
        Content = area;
    }

    private async Task SignInAndFindAsync()
    {
        _error = null;
        try
        {
            if (!SyncService.SignedIn)
            {
                _busy = "Waiting for Google sign-in…";
                Build();
                await SyncService.SignInAsync();
            }
            _busy = "Looking for the shop on Google Drive…";
            Build();
            _shop = await SyncService.FindShopAsync();
            _searched = true;
        }
        catch (Exception ex)
        {
            if (ex is not (SyncSignInException or SyncRemoteException)) Log.Error("Join shop", ex);
            _error = ex.Message;
        }
        finally
        {
            _busy = null;
            Build();
        }
    }

    private async Task JoinAsync()
    {
        if (_shop == null) return;
        _error = null;
        _busy = $"Downloading {_shop.Info.ShopName}…";
        Build();
        try
        {
            await SyncService.JoinAsync(_shop);
            await DisplayAlert("Shop downloaded", $"This device now belongs to {_shop.Info.ShopName}.\n\nLog in with your usual username and password.", "OK");
            AppSettings.UpdateWindowTitle();
            GoTo(new LoginPage());
        }
        catch (Exception ex)
        {
            if (ex is not (SyncSignInException or SyncRemoteException)) Log.Error("Join shop", ex);
            _error = ex.Message;
            _busy = null;
            Build();
        }
    }

    private static void GoTo(Page page)
    {
        var window = Application.Current?.Windows.FirstOrDefault();
        if (window != null) window.Page = page;
    }

    private static View Line(string left, string right)
    {
        var g = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star) }, ColumnSpacing = 12 };
        g.Add(new Label { Text = left, FontSize = 13, TextColor = Ui.Muted, VerticalOptions = LayoutOptions.Center }, 0, 0);
        g.Add(new Label { Text = right, FontSize = 14, FontFamily = Ui.FontStrong, TextColor = Ui.Ink, HorizontalTextAlignment = TextAlignment.End, LineBreakMode = LineBreakMode.WordWrap }, 1, 0);
        return g;
    }
}
