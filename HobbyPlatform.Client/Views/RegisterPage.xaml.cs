using HobbyPlatform.Client.Services;

namespace HobbyPlatform.Client.Views;

public partial class RegisterPage : ContentPage
{
    private readonly AuthService _auth;

    public RegisterPage()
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

    private async void OnRegisterClicked(object? sender, EventArgs e)
    {
        ErrorLabel.IsVisible = false;

        var name = NameEntry.Text?.Trim() ?? string.Empty;
        var email = EmailEntry.Text?.Trim() ?? string.Empty;
        var password = PasswordEntry.Text ?? string.Empty;
        var confirm = ConfirmEntry.Text ?? string.Empty;

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(password))
        {
            ShowError("Заповніть ім'я, email і пароль.");
            return;
        }

        if (!email.Contains('@') || !email.Contains('.'))
        {
            ShowError("Вкажіть коректний email.");
            return;
        }

        if (password.Length < 4)
        {
            ShowError("Пароль має містити щонайменше 4 символи.");
            return;
        }

        if (password != confirm)
        {
            ShowError("Паролі не збігаються.");
            return;
        }

        RegisterButton.IsEnabled = false;
        try
        {
            var result = await _auth.RegisterAsync(name, email, password);
            if (!result.Success)
            {
                ShowError(result.Error ?? "Не вдалося створити акаунт.");
                return;
            }

            MainThread.BeginInvokeOnMainThread(async () =>
            {
                try
                {
                    var shell = AppNavigator.ShowShell();
                    await shell.GoToAsync(nameof(OnboardingPage));
                }
                catch (Exception ex)
                {
                    App.LogClientException("RegisterPage.NavigateAfterRegistration", ex);
                    ShowError("Акаунт створено, але не вдалося відкрити наступну сторінку. Перезапустіть застосунок.");
                }
            });
        }
        finally
        {
            RegisterButton.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        ErrorLabel.Text = message;
        ErrorLabel.IsVisible = true;
    }
}
