using Shop.App.Data;

namespace Shop.App;

public class App : Application
{
    public App()
    {
        UserAppTheme = AppTheme.Light;
        Db.Init();
    }

    protected override Window CreateWindow(IActivationState? activationState)
    {
        return new Window(new AppShell()) { Title = "Retail Shop" };
    }
}
