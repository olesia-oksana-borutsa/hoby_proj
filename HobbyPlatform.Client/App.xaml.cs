using HobbyPlatform.Client.Services;

namespace HobbyPlatform.Client;

public partial class App : Application
{
	private readonly AuthService _auth;

	public App(AuthService auth)
	{
		InitializeComponent();
		_auth = auth;
	}

	protected override Window CreateWindow(IActivationState? activationState)
	{
		Page root = _auth.IsLoggedIn
			? new AppShell()
			: CreateLoginNavigation();

		return new Window(root);
	}

	internal static NavigationPage CreateLoginNavigation()
	{
		return new NavigationPage(new Views.LoginPage())
		{
			BarBackgroundColor = Color.FromArgb("#0E1F16"),
			BarTextColor = Color.FromArgb("#E7F2EB")
		};
	}
}
