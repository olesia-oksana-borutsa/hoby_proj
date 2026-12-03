using HobbyPlatform.Client.Services;
using Microsoft.Extensions.Logging;
using CommunityToolkit.Maui;
using Microsoft.Maui.LifecycleEvents;

namespace HobbyPlatform.Client;

public static class MauiProgram
{
	public static MauiApp CreateMauiApp()
	{
		var builder = MauiApp.CreateBuilder();
		builder
			.UseMauiApp<App>()
			.UseMauiCommunityToolkit()
			.UseMauiCommunityToolkitMediaElement()
			.ConfigureFonts(fonts =>
			{
				fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
				fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
			});

#if WINDOWS
		builder.ConfigureLifecycleEvents(events =>
			events.AddWindows(windows =>
				windows.OnWindowCreated(_ => App.RegisterWindowsUnhandledExceptionHandler())));
#endif

		builder.Services.AddSingleton(_ => new HttpClient
		{
			BaseAddress = new Uri("http://localhost:5210/")
		});
		builder.Services.AddSingleton<AuthService>();
		builder.Services.AddSingleton<HobbyApiService>();

#if DEBUG
		builder.Logging.AddDebug();
#endif

		return builder.Build();
	}
}
