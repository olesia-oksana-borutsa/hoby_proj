using HobbyPlatform.Client.Services;

namespace HobbyPlatform.Client.Views;

public partial class LoginPage : ContentPage
{
    private readonly AuthService _auth;

    public LoginPage()
    {
        InitializeComponent();
        _auth = ServiceHelper.Get<AuthService>();
    }

    protected override void OnSizeAllocated(double width, double height)
    {
        base.OnSizeAllocated(width, height);
        if (width > 0)
            FormCard.WidthRequest = width >= 600 ? 420 : Math.Max(0, width - 48);
    }

    private async void OnLoginClicked(object? sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;

        var email = EmailEntry.Text?.Trim() ?? string.Empty;
        var password = PasswordEntry.Text ?? string.Empty;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ShowError("Вкажіть email і пароль.");
            return;
        }

        LoginButton.IsEnabled = false;
        try
        {
            var result = await _auth.LoginAsync(email, password);
            if (!result.Success)
            {
                ShowError(result.Error ?? "Не вдалося увійти.");
                return;
            }

            var shell = AppNavigator.ShowShell();
            if (result.Session is { HasCompletedOnboarding: false })
            {
                try
                {
                    await shell.GoToAsync(nameof(OnboardingPage));
                }
                catch (Exception ex)
                {
                    App.LogClientException("LoginPage.NavigateToOnboarding", ex);
                    ShowError("Не вдалося відкрити налаштування профілю. Спробуйте ще раз.");
                }
            }
        }
        finally
        {
            LoginButton.IsEnabled = true;
        }
    }

    private async void OnRegisterClicked(object? sender, EventArgs e)
    {
        await Navigation.PushAsync(new RegisterPage());
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }
}
