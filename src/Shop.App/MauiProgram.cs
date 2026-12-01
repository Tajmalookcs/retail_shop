using Shop.App.Data;

namespace Shop.App;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        // Record every crash so we can see why the app stopped.
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            Log.Error("Unhandled (app closing)", e.ExceptionObject as Exception);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            Log.Error("Background task", e.Exception);
            e.SetObserved();
        };
#if ANDROID
        Android.Runtime.AndroidEnvironment.UnhandledExceptionRaiser += (_, e) =>
        {
            Log.Error("Android", e.Exception);
        };
#endif

        Log.Info($"App started. Version {AppInfo.Current.VersionString}, {DeviceInfo.Platform} {DeviceInfo.VersionString}");

        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>();
        return builder.Build();
    }
}
