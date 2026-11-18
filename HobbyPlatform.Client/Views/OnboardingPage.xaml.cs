using System.Globalization;
using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Dtos.User;

namespace HobbyPlatform.Client.Views;

public partial class OnboardingPage : ContentPage
{
    private readonly HobbyApiService _apiService;
    private readonly AuthService _auth;

    public OnboardingPage()
    {
        InitializeComponent();
        _apiService = ServiceHelper.Get<HobbyApiService>();
        _auth = ServiceHelper.Get<AuthService>();
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            await DisplayAlertAsync("Потрібен вхід", "Увійдіть в акаунт, щоб зберегти параметри.", "OK");
            AppNavigator.ShowLogin();
            return;
        }

        var budgetText = (BudgetEntry.Text ?? string.Empty).Trim().Replace(',', '.');
        if (!decimal.TryParse(budgetText, NumberStyles.Number, CultureInfo.InvariantCulture, out var budget))
            budget = 0;

        var dto = new SaveOnboardingDto
        {
            UserId = userId.Value,
            FreeHoursPerWeek = (int)Math.Round(HoursSlider.Value),
            MonthlyBudget = budget,
            PreferredActivityType = FirstToken(ActivityTypePicker.SelectedItem?.ToString(), "Calm"),
            PreferredFormat = FirstToken(FormatPicker.SelectedItem?.ToString(), "Individual")
        };

        try
        {
            var error = await _apiService.SaveOnboardingAsync(dto);
            if (error is null)
            {
                _auth.MarkOnboardingCompleted();
                await DisplayAlertAsync("Успіх", "Налаштування збережено. Каталог і профіль тепер прив'язані до вашого акаунта.", "OK");
            }
            else
            {
                await DisplayAlertAsync("Помилка", error, "OK");
            }
        }
        catch
        {
            await DisplayAlertAsync("Помилка", "Не вдалося зберегти налаштування. Перевірте з'єднання з API.", "OK");
        }
    }

    private static string FirstToken(string? value, string fallback)
    {
        if (string.IsNullOrWhiteSpace(value))
            return fallback;

        return value.Split(' ', StringSplitOptions.RemoveEmptyEntries)[0];
    }
}
