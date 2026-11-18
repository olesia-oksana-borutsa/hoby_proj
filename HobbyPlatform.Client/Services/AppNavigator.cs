using HobbyPlatform.Client.Views;

namespace HobbyPlatform.Client.Services;

public static class AppNavigator
{
    public static AppShell ShowShell()
    {
        var shell = new AppShell();
        var window = Application.Current?.Windows.FirstOrDefault();
        if (window is not null)
            window.Page = shell;

        return shell;
    }

    public static void ShowLogin()
    {
        var window = Application.Current?.Windows.FirstOrDefault();
        if (window is null)
            return;

        var navigation = new NavigationPage(new LoginPage())
        {
            BarBackgroundColor = Color.FromArgb("#0E1F16"),
            BarTextColor = Color.FromArgb("#E7F2EB")
        };

        window.Page = navigation;
    }
}
