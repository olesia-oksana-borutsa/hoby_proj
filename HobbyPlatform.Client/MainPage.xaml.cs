using HobbyPlatform.Client.Services;

namespace HobbyPlatform.Client;

public partial class MainPage : ContentPage
{
    private readonly HobbyApiService _apiService;

    public MainPage()
    {
        InitializeComponent();
        _apiService = ServiceHelper.Get<HobbyApiService>();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        if (HobbiesCollectionView.ItemsSource is null)
            await LoadHobbiesAsync();
    }

    private async void OnLoadHobbiesClicked(object? sender, EventArgs e) =>
        await LoadHobbiesAsync();

    private async void OnFilterChanged(object? sender, EventArgs e) =>
        await LoadHobbiesAsync();

    private async void OnCardFavoriteClicked(object? sender, EventArgs e)
    {
        var userId = ServiceHelper.Get<AuthService>().CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (sender is Button button && button.CommandParameter is Guid hobbyId)
        {
            await _apiService.ToggleFavoriteAsync(hobbyId, userId.Value);
            button.Text = button.Text == "❤️" ? "🤍" : "❤️";
            button.BackgroundColor = Color.FromArgb(button.Text == "❤️" ? "#C86D51" : "#FFFFFF");
        }
    }

    private async void OnSearchClicked(object? sender, EventArgs e) =>
        await LoadHobbiesAsync();

    private async void OnHobbySelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not HobbyPlatform.Shared.Entities.HobbyEntity hobby)
            return;

        HobbiesCollectionView.SelectedItem = null;
        await Shell.Current.GoToAsync($"HobbyDetailPage?hobbyId={hobby.Id}");
    }

    private async Task LoadHobbiesAsync()
    {
        try
        {
            var hobbies = await _apiService.GetHobbiesAsync(HobbySearchBar.Text);
            var category = CategoryFilterPicker.SelectedItem?.ToString();
            if (!string.IsNullOrEmpty(category) && category != "Усі категорії")
                hobbies = hobbies.Where(h => h.Category == category).ToList();
            var difficulty = DifficultyFilterPicker.SelectedItem?.ToString();
            if (!string.IsNullOrEmpty(difficulty) && difficulty != "Усі рівні")
                hobbies = hobbies.Where(h => h.Difficulty == difficulty).ToList();
            var format = FormatFilterPicker.SelectedItem?.ToString();
            if (!string.IsNullOrEmpty(format) && format != "Усі формати")
                hobbies = hobbies.Where(h => h.Format == format).ToList();
            HobbiesCollectionView.ItemsSource = hobbies;
            StatusLabel.IsVisible = hobbies.Count == 0;
            StatusLabel.Text = string.IsNullOrWhiteSpace(HobbySearchBar.Text)
                ? "У базі поки немає хобі."
                : "Нічого не знайдено за цим запитом.";
        }
        catch
        {
            HobbiesCollectionView.ItemsSource = Array.Empty<object>();
            StatusLabel.IsVisible = true;
            StatusLabel.Text = "Не вдалося завантажити каталог. Перевірте, чи запущено API.";
        }
    }
}
