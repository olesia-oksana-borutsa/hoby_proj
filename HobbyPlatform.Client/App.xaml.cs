using HobbyPlatform.Client.Services;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace HobbyPlatform.Client;

public partial class App : Application
{
	private const string CrashLogPath = @"D:\hobby_proj\client_crash.log";
	private static readonly object CrashLogLock = new();
	private static int _globalHandlersRegistered;
	private static int _windowsHandlerRegistered;
	private readonly AuthService _auth;

	public App(AuthService auth)
	{
		InitializeComponent();
		_auth = auth;
		RegisterGlobalExceptionHandlers();
	}

	internal static void RegisterWindowsUnhandledExceptionHandler()
	{
#if WINDOWS
		if (Interlocked.Exchange(ref _windowsHandlerRegistered, 1) != 0)
			return;

		var windowsApplication = Microsoft.UI.Xaml.Application.Current;
		if (windowsApplication is null)
		{
			Interlocked.Exchange(ref _windowsHandlerRegistered, 0);
			return;
		}

		windowsApplication.UnhandledException += OnWindowsUnhandledException;
#endif
	}

	private static void RegisterGlobalExceptionHandlers()
	{
		if (Interlocked.Exchange(ref _globalHandlersRegistered, 1) != 0)
			return;

		AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
		TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;
	}

	private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
	{
		var details = e.ExceptionObject is Exception exception
			? $"{exception}{Environment.NewLine}IsTerminating: {e.IsTerminating}"
			: e.ExceptionObject?.ToString() ?? "Невідомий об'єкт винятку.";
		ReportCrash("AppDomain.CurrentDomain.UnhandledException", details);
	}

	private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
	{
		ReportCrash("TaskScheduler.UnobservedTaskException", e.Exception.ToString());
		e.SetObserved();
	}

#if WINDOWS
	private static void OnWindowsUnhandledException(
		object sender,
		Microsoft.UI.Xaml.UnhandledExceptionEventArgs e)
	{
		ReportCrash("Microsoft.UI.Xaml.Application.UnhandledException", e.Exception.ToString());
		e.Handled = true;
	}
#endif

	private static void ReportCrash(string source, string details)
	{
		WriteCrashLog(source, details);
		ShowCrashMessage(source);
	}

	internal static void LogClientException(string source, Exception exception)
	{
		WriteCrashLog(source, exception.ToString());
	}

	private static void WriteCrashLog(string source, string details)
	{
		var entry = $"{DateTimeOffset.Now:O} [{source}]{Environment.NewLine}{details}{Environment.NewLine}{Environment.NewLine}";
		try
		{
			lock (CrashLogLock)
				File.AppendAllText(CrashLogPath, entry, Encoding.UTF8);
		}
		catch (Exception loggingException)
		{
			Debug.WriteLine($"Could not write crash log to {CrashLogPath}: {loggingException}");
		}
	}

	private static void ShowCrashMessage(string source)
	{
		var message = $"Сталася помилка клієнта ({source}).{Environment.NewLine}" +
			$"Деталі записано у файл:{Environment.NewLine}{CrashLogPath}";
#if WINDOWS
		try
		{
			_ = MessageBoxW(IntPtr.Zero, message, "HobbyPlatform — помилка", 0x10);
		}
		catch (Exception dialogException)
		{
			Debug.WriteLine($"Could not show crash message: {dialogException}");
		}
#else
		MainThread.BeginInvokeOnMainThread(async () =>
		{
			try
			{
				var page = Current?.Windows.FirstOrDefault()?.Page;
				if (page is not null)
					await page.DisplayAlert("Помилка", message, "Зрозуміло");
			}
			catch (Exception dialogException)
			{
				Debug.WriteLine($"Could not show crash message: {dialogException}");
			}
		});
#endif
	}

#if WINDOWS
	[DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
#endif

	protected override Window CreateWindow(IActivationState? activationState)
	{
		var window = new Window(CreateLoginNavigation());
		_ = RestoreSessionAsync(window);
		return window;
	}

	private async Task RestoreSessionAsync(Window window)
	{
		if (!await _auth.ValidateSessionAsync())
			return;

		MainThread.BeginInvokeOnMainThread(() =>
		{
			var shell = new AppShell();
			window.Page = shell;
		});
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
