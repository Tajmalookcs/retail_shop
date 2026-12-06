using Android.App;
using Android.Content.PM;

namespace Shop.App;

[Activity(Theme = "@style/Maui.SplashTheme", MainLauncher = true, LaunchMode = LaunchMode.SingleTop,
    ConfigurationChanges = ConfigChanges.ScreenSize | ConfigChanges.Orientation | ConfigChanges.UiMode |
                           ConfigChanges.ScreenLayout | ConfigChanges.SmallestScreenSize | ConfigChanges.Density)]
public class MainActivity : MauiAppCompatActivity
{
    protected override void OnCreate(Android.OS.Bundle? savedInstanceState)
    {
        base.OnCreate(savedInstanceState);
        // Status bar in the page colour with dark icons (Spatial UI theme).
        if (Window != null)
        {
            Window.SetStatusBarColor(Android.Graphics.Color.ParseColor("#D9DFEA"));
            Window.SetNavigationBarColor(Android.Graphics.Color.ParseColor("#D9DFEA"));
            var controller = AndroidX.Core.View.WindowCompat.GetInsetsController(Window, Window.DecorView);
            controller.AppearanceLightStatusBars = true;
            controller.AppearanceLightNavigationBars = true;
        }
    }
}
