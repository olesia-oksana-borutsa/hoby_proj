using HobbyPlatform.Client.Services;
using HobbyPlatform.Client.Helpers;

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
        await AnimationHelper.AnimatePageEntryAsync(PageContent);
        if (PageContent.ItemsSource is null)
            await LoadHobbiesAsync();
        AnimationHelper.AttachPressAnimations(PageContent);
    }

    private async void OnLoadHobbiesClicked(object? sender, EventArgs e) =>
        await LoadHobbiesAsync();

    private async void OnFilterChanged(object? sender, EventArgs e) =>
        await LoadHobbiesAsync();

    private async void OnCardFavoriteClicked(object? sender, TappedEventArgs e)
    {
        var userId = ServiceHelper.Get<AuthService>().CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (sender is TapGestureRecognizer tap && tap.CommandParameter is Guid hobbyId)
        {
            if (await _apiService.ToggleFavoriteAsync(hobbyId, userId.Value) &&
                PageContent.ItemsSource is IEnumerable<HobbyPlatform.Shared.Entities.HobbyEntity> hobbies)
            {
                var hobby = hobbies.FirstOrDefault(item => item.Id == hobbyId);
                if (hobby is not null)
                {
                    hobby.IsFavorite = !hobby.IsFavorite;
                    PageContent.ItemsSource = hobbies.ToList();
                }
            }
        }
    }

    private async void OnSearchClicked(object? sender, EventArgs e) =>
        await LoadHobbiesAsync();

    private async void OnHobbySelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not HobbyPlatform.Shared.Entities.HobbyEntity hobby)
            return;

        PageContent.SelectedItem = null;
        await Shell.Current.GoToAsync($"HobbyDetailPage?hobbyId={hobby.Id}");
    }

    private async void OnHobbyCardPressed(object? sender, TappedEventArgs e)
    {
        if (sender is Border border)
            await AnimationHelper.AnimatePressAsync(border);
    }

    private async void OnActivityActionClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: HobbyPlatform.Shared.Entities.HobbyEntity hobby })
            return;

        var userId = ServiceHelper.Get<AuthService>().CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        if (!hobby.IsSubscribed)
        {
            var (success, error) = await _apiService.SubscribeAsync(hobby.Id, userId.Value);
            if (!success)
            {
                await DisplayAlertAsync(
                    "Не вдалося записатися",
                    error ?? "Спробуйте ще раз пізніше.",
                    "Зрозуміло");
                return;
            }
        }

        await Shell.Current.GoToAsync($"HobbyDetailPage?hobbyId={hobby.Id}");
    }

    private async void OnCraftMapClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//CraftMapPage");

    private async Task LoadHobbiesAsync()
    {
        try
        {
            var userId = ServiceHelper.Get<AuthService>().CurrentUserId ?? Guid.Empty;
            var hobbies = await _apiService.GetHobbiesAsync(HobbySearchBar.Text, userId);
            var category = CategoryFilterPicker.SelectedItem?.ToString();
            if (!string.IsNullOrEmpty(category) && category != "Усі категорії")
                hobbies = hobbies.Where(h => h.Category == category).ToList();
            var difficulty = DifficultyFilterPicker.SelectedItem?.ToString();
            if (!string.IsNullOrEmpty(difficulty) && difficulty != "Усі рівні")
                hobbies = hobbies.Where(h => h.Difficulty == difficulty).ToList();
            var format = FormatFilterPicker.SelectedItem?.ToString();
            if (!string.IsNullOrEmpty(format) && format != "Усі формати")
                hobbies = hobbies.Where(h => h.Format == format).ToList();
            PageContent.ItemsSource = hobbies;
            StatusLabel.IsVisible = hobbies.Count == 0;
            StatusLabel.Text = string.IsNullOrWhiteSpace(HobbySearchBar.Text)
                ? "У базі поки немає хобі."
                : "Нічого не знайдено за цим запитом.";
        }
        catch
        {
            PageContent.ItemsSource = Array.Empty<HobbyPlatform.Shared.Entities.HobbyEntity>();
            StatusLabel.IsVisible = true;
            StatusLabel.Text = "Не вдалося завантажити каталог. Перевірте, чи запущено API.";
        }
    }
}
