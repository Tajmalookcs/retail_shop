using Shop.App.Data;

namespace Shop.App;

public class App : Application
{
    public App()
    {
        UserAppTheme = AppTheme.Light;
        try
        {
            Db.Init();
            Licence.Refresh();
        }
        catch (Exception ex)
        {
            Log.Error("Database start-up", ex);
            throw;
        }
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        // "Remember me" logs straight in; otherwise show the login screen.
        Page start = Auth.TryAutoLogin() ? new AppShell() : new Pages.LoginPage();
        return new Window(start) { Title = AppSettings.WindowTitle };
    }
}
