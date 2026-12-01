using Microsoft.UI.Xaml;

namespace Shop.App.WinUI;

public partial class App : MauiWinUIApplication
{
    public App()
    {
        this.InitializeComponent();

        // Keep the app open when a screen hits an error; write it to the log instead of closing.
        this.UnhandledException += (_, e) =>
        {
            Shop.App.Data.Log.Error("Windows UI", e.Exception);
            e.Handled = true;
        };
    }

    protected override MauiApp CreateMauiApp() => Shop.App.MauiProgram.CreateMauiApp();
}
