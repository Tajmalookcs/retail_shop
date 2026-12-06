using Shop.App.Data;
using Shop.App.UI;

namespace Shop.App.Pages;

/// <summary>Result of one scanned code in continuous mode (Sale screen).</summary>
public enum ScanOutcome { Added, NotFound }

/// <summary>
/// Barcode scanning with the phone camera (Android, Google ML Kit via BarcodeScanning.Native.Maui, MIT).
/// The PC keeps using a USB scanner, so <see cref="Available"/> is false there.
/// </summary>
public static class CameraScanner
{
    public static bool Available => DeviceInfo.Platform == DevicePlatform.Android;

    /// <summary>Scans one code and closes (product form). Null if closed without a code.</summary>
    public static async Task<string?> ScanOnceAsync(INavigation nav)
    {
#if ANDROID
        var page = new ScannerPage(null);
        await nav.PushModalAsync(page);
        return await page.Result;
#else
        await Task.CompletedTask;
        return null;
#endif
    }

    /// <summary>
    /// Keeps scanning (Sale screen). <paramref name="onCode"/> handles each new code and returns the text for
    /// the bottom strip; a code that is not found closes the camera and is returned.
    /// </summary>
    public static async Task<string?> ScanManyAsync(INavigation nav, Func<string, (ScanOutcome Outcome, string Text)> onCode)
    {
#if ANDROID
        var page = new ScannerPage(onCode);
        await nav.PushModalAsync(page);
        return await page.Result;
#else
        await Task.CompletedTask;
        return null;
#endif
    }

    /// <summary>The camera button used in search boxes and next to barcode fields.</summary>
    public static View Button(Func<Task> onTap)
    {
        var b = new Border
        {
            WidthRequest = 36, HeightRequest = 36, StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
            BackgroundColor = Ui.AccentSoft,
            VerticalOptions = LayoutOptions.Center,
            Content = Ui.Icon(Ui.Glyph.Camera, 19, Ui.OnAccent)
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await onTap();
        b.GestureRecognizers.Add(tap);
        return b;
    }
}

#if ANDROID
/// <summary>Full-screen camera with a scan frame, torch and close; continuous mode shows the last item.</summary>
internal class ScannerPage : ContentPage
{
    private readonly Func<string, (ScanOutcome Outcome, string Text)>? _onCode;
    private readonly TaskCompletionSource<string?> _done = new();
    private readonly BarcodeScanning.CameraView _camera;
    private readonly Label _status;
    private string _lastCode = "";
    private DateTime _lastAt;
    private bool _closing;

    public Task<string?> Result => _done.Task;

    public ScannerPage(Func<string, (ScanOutcome Outcome, string Text)>? onCode)
    {
        _onCode = onCode;
        BackgroundColor = Colors.Black;
        Shell.SetNavBarIsVisible(this, false);

        _camera = new BarcodeScanning.CameraView
        {
            VibrationOnDetected = false, // we vibrate once per accepted code
            TapToFocusEnabled = true,
            BarcodeSymbologies = BarcodeScanning.BarcodeFormats.Ean13 | BarcodeScanning.BarcodeFormats.Ean8 |
                                 BarcodeScanning.BarcodeFormats.Upca | BarcodeScanning.BarcodeFormats.Upce |
                                 BarcodeScanning.BarcodeFormats.Code128 | BarcodeScanning.BarcodeFormats.Code39 |
                                 BarcodeScanning.BarcodeFormats.QRCode
        };
        _camera.OnDetectionFinished += OnDetected;

        // Scan frame in the middle
        var frame = new Border
        {
            WidthRequest = 280, HeightRequest = 170,
            Stroke = Ui.Accent, StrokeThickness = 3,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.RoundRectangle { CornerRadius = 22 },
            BackgroundColor = Colors.Transparent,
            HorizontalOptions = LayoutOptions.Center, VerticalOptions = LayoutOptions.Center,
            InputTransparent = true
        };

        // Top: close + torch
        var top = new Grid
        {
            ColumnDefinitions = { new ColumnDefinition(GridLength.Auto), new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) },
            Padding = new Thickness(16, 18), VerticalOptions = LayoutOptions.Start
        };
        top.Add(CircleButton(Ui.Glyph.Close, async () => await Close(null)), 0, 0);
        top.Add(new Label
        {
            Text = onCode == null ? "Scan barcode" : "Scan items", TextColor = Colors.White, FontFamily = Ui.FontStrong, FontSize = 16,
            HorizontalTextAlignment = TextAlignment.Center, VerticalOptions = LayoutOptions.Center
        }, 1, 0);
        top.Add(CircleButton(Ui.Glyph.Bolt, () => { _camera.TorchOn = !_camera.TorchOn; return Task.CompletedTask; }), 2, 0);

        // Bottom strip
        _status = new Label
        {
            Text = onCode == null ? "Point the camera at the barcode." : "Point the camera at an item. Each scan adds it to the bill.",
            TextColor = Ui.Ink, FontSize = 14, LineBreakMode = LineBreakMode.WordWrap, VerticalOptions = LayoutOptions.Center
        };
        var bottomGrid = new Grid { ColumnDefinitions = { new ColumnDefinition(GridLength.Star), new ColumnDefinition(GridLength.Auto) }, ColumnSpacing = 10 };
        bottomGrid.Add(_status, 0, 0);
        if (onCode != null) bottomGrid.Add(Ui.Primary("Done", async (_, _) => await Close(null)), 1, 0);
        var bottom = Ui.Card(bottomGrid, null, new Thickness(16, 12));
        bottom.Margin = new Thickness(14, 0, 14, 24);
        bottom.VerticalOptions = LayoutOptions.End;

        var root = new Grid();
        root.Add(_camera);
        root.Add(frame);
        root.Add(top);
        root.Add(bottom);
        Content = root;
    }

    private static View CircleButton(string glyph, Func<Task> onTap)
    {
        var b = new Border
        {
            WidthRequest = 44, HeightRequest = 44, StrokeThickness = 0,
            StrokeShape = new Microsoft.Maui.Controls.Shapes.Ellipse(),
            BackgroundColor = Color.FromRgba(255, 255, 255, 0.85),
            Content = Ui.Icon(glyph, 22, Ui.Ink)
        };
        var tap = new TapGestureRecognizer();
        tap.Tapped += async (_, _) => await onTap();
        b.GestureRecognizers.Add(tap);
        return b;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        bool allowed;
        try { allowed = await BarcodeScanning.Methods.AskForRequiredPermissionAsync(); }
        catch (Exception ex) { Log.Error("Camera permission", ex); allowed = false; }
        if (!allowed)
        {
            await DisplayAlert("Camera not allowed",
                "To scan with the camera, allow Camera for this app: phone Settings → Apps → My Store → Permissions → Camera.", "OK");
            await Close(null);
            return;
        }
        _camera.CameraEnabled = true;
    }

    protected override void OnDisappearing()
    {
        _camera.CameraEnabled = false;
        base.OnDisappearing();
    }

    // Android back button closes the scanner.
    protected override bool OnBackButtonPressed()
    {
        _ = Close(null);
        return true;
    }

    private async void OnDetected(object? sender, BarcodeScanning.OnDetectionFinishedEventArg e)
    {
        if (_closing || e.BarcodeResults.Count == 0) return;
        var first = e.BarcodeResults.First();
        var code = (string.IsNullOrEmpty(first.RawValue) ? first.DisplayValue : first.RawValue)?.Trim() ?? "";
        if (code.Length == 0) return;

        // The camera sees the same code many times a second: count it again only after 1.5 seconds.
        if (code == _lastCode && DateTime.Now - _lastAt < TimeSpan.FromSeconds(1.5)) return;
        _lastCode = code;
        _lastAt = DateTime.Now;
        Feedback();

        if (_onCode == null)
        {
            await Close(code); // product form: one scan
            return;
        }

        var (outcome, text) = _onCode(code);
        if (outcome == ScanOutcome.NotFound)
        {
            await Close(code); // Sale screen shows "not found" (and "Add new product" for the Admin)
            return;
        }
        _status.Text = text;
    }

    private static void Feedback()
    {
        try { Vibration.Default.Vibrate(TimeSpan.FromMilliseconds(70)); } catch { }
        try
        {
            var tone = new Android.Media.ToneGenerator(Android.Media.Stream.Notification, 80);
            tone.StartTone(Android.Media.Tone.PropBeep, 120);
            _ = Task.Delay(400).ContinueWith(_ => tone.Release());
        }
        catch { }
    }

    private async Task Close(string? code)
    {
        if (_closing) return;
        _closing = true;
        _camera.CameraEnabled = false;
        try { await Navigation.PopModalAsync(); }
        catch (Exception ex) { Log.Error("Close scanner", ex); }
        _done.TrySetResult(code);
    }
}
#endif
