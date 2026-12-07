using HobbyPlatform.Client.Services;
using HobbyPlatform.Client.Helpers;

namespace HobbyPlatform.Client.Views;

public partial class HotEventsPage : ContentPage
{
    private readonly HobbyApiService _api;
    private readonly AuthService _auth;
    private IDispatcherTimer? _timer;

    public HotEventsPage()
    {
        InitializeComponent();
        _api = ServiceHelper.Get<HobbyApiService>();
        _auth = ServiceHelper.Get<AuthService>();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimatePageEntryAsync(PageContent);
        await LoadAsync();
        AnimationHelper.AttachPressAnimations(PageContent);
        _timer = Dispatcher.CreateTimer();
        _timer.Interval = TimeSpan.FromSeconds(1);
        _timer.Tick += (_, _) => UpdateCountdowns();
        _timer.Start();
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        _timer?.Stop();
    }

    private async Task LoadAsync()
    {
        var items = await _api.GetHotEventsAsync(_auth.CurrentUserId ?? Guid.Empty);
        HotCollectionView.ItemsSource = items;
    }

    private void UpdateCountdowns()
    {
        if (HotCollectionView.ItemsSource is not IEnumerable<HobbyPlatform.Shared.Entities.HobbyEntity> items)
            return;
        foreach (var label in HotCollectionView.GetVisualTreeDescendants().OfType<Label>()
                     .Where(l => l.StyleId == "HotCountdown"))
        {
            if (label.BindingContext is not HobbyPlatform.Shared.Entities.HobbyEntity item ||
                item.StartDate is null)
            {
                label.Text = string.Empty;
                continue;
            }

            var remaining = item.StartDate.Value.ToUniversalTime() - DateTime.UtcNow;
            if (remaining < TimeSpan.Zero)
            {
                label.Text = "Старт відбувся";
                continue;
            }
            label.Text = $"⏳ До старту: {remaining.Days} дн. {remaining.Hours} год. " +
                         $"{remaining.Minutes} хв. {remaining.Seconds} сек.";
        }
    }

    private async void OnOpenClicked(object? sender, EventArgs e)
    {
        if (sender is Button button && button.CommandParameter is Guid hobbyId)
        {
            await Shell.Current.GoToAsync($"HobbyDetailPage?hobbyId={hobbyId}");
        }
    }

    private async void OnCraftMapClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//CraftMapPage");

    private async void OnCardFavoriteClicked(object? sender, TappedEventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (sender is not TapGestureRecognizer tap || tap.CommandParameter is not Guid hobbyId ||
            HotCollectionView.ItemsSource is not IEnumerable<HobbyPlatform.Shared.Entities.HobbyEntity> items)
            return;

        if (await _api.ToggleFavoriteAsync(hobbyId, userId.Value))
        {
            var hobby = items.FirstOrDefault(item => item.Id == hobbyId);
            if (hobby is not null)
            {
                hobby.IsFavorite = !hobby.IsFavorite;
                HotCollectionView.ItemsSource = items.ToList();
            }
        }
    }

    private async void OnRefreshClicked(object? sender, EventArgs e) =>
        await LoadAsync();
}
