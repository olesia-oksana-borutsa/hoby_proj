using HobbyPlatform.Client.Views;

namespace HobbyPlatform.Client;

public partial class AppShell : Shell
{
	private static bool _routesRegistered;

	public AppShell()
	{
		InitializeComponent();
		if (_routesRegistered)
			return;

		Routing.RegisterRoute("HobbyDetailPage", typeof(HobbyPlatform.Client.Views.HobbyDetailPage));
		Routing.RegisterRoute("CourseEditorPage", typeof(HobbyPlatform.Client.Views.CourseEditorPage));
		Routing.RegisterRoute(nameof(OnboardingPage), typeof(OnboardingPage));
		Routing.RegisterRoute(nameof(UserPublicProfilePage), typeof(UserPublicProfilePage));
		_routesRegistered = true;
	}
}
