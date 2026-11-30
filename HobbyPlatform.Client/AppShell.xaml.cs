namespace HobbyPlatform.Client;

public partial class AppShell : Shell
{
	public AppShell()
	{
		InitializeComponent();
		Routing.RegisterRoute("HobbyDetailPage", typeof(HobbyPlatform.Client.Views.HobbyDetailPage));
		Routing.RegisterRoute("CourseEditorPage", typeof(HobbyPlatform.Client.Views.CourseEditorPage));
		Routing.RegisterRoute("OnboardingPage", typeof(HobbyPlatform.Client.Views.OnboardingPage));
		Routing.RegisterRoute("UserPublicProfilePage", typeof(HobbyPlatform.Client.Views.UserPublicProfilePage));
	}
}
