using HobbyPlatform.Client.Services;

namespace HobbyPlatform.Client.Views;

public partial class HotEventsPage : ContentPage
{
    private readonly HobbyApiService _api;
    private IDispatcherTimer? _timer;

    public HotEventsPage()
    {
        InitializeComponent();
        _api = ServiceHelper.Get<HobbyApiService>();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadAsync();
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
        var items = await _api.GetHotEventsAsync();
        HotCollectionView.ItemsSource = items;
        StatusLabel.IsVisible = items.Count == 0;
        StatusLabel.Text = "Наразі немає активних акцій або найближчих стартів.";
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
            await Shell.Current.GoToAsync($"HobbyDetailPage?hobbyId={hobbyId}");
    }
}
