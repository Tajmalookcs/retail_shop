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
        }
        catch (Exception ex)
        {
            Log.Error("Database start-up", ex);
            throw;
        }
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell()) { Title = "Retail Shop" };
    }
}
