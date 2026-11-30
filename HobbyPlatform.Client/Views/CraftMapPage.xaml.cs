using HobbyPlatform.Client.Helpers;
using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Dtos.Hobbies;
using System.Globalization;

namespace HobbyPlatform.Client.Views;

public partial class CraftMapPage : ContentPage
{
    private readonly HobbyApiService _api;
    private List<CraftPlaceDto> _allPlaces = [];
    private string _selectedType = "All";
    private bool _mapReady;
    private CraftPlaceDto? _pendingLocationFocus;

    public CraftMapPage()
    {
        InitializeComponent();
        _api = ServiceHelper.Get<HobbyApiService>();
        CraftMapWebView.Navigated += OnMapNavigated;
        UpdateFilterStyles();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimatePageEntryAsync(PageContent);
        await LoadPlacesAsync();
        AnimationHelper.AttachPressAnimations(PageContent);
    }

    private async Task LoadPlacesAsync()
    {
        StatusLabel.Text = "Завантажуємо локації...";
        StatusLabel.IsVisible = true;
        try
        {
            _allPlaces = await _api.GetCraftPlacesAsync();
        }
        catch (HttpRequestException)
        {
            _allPlaces = [];
            StatusLabel.Text = "Не вдалося завантажити місця. Перевірте з'єднання з API.";
            CraftPlacesCollectionView.ItemsSource = _allPlaces;
            StatusLabel.IsVisible = true;
            ApplyFilter();
            return;
        }

        StatusLabel.IsVisible = false;
        ApplyFilter();
    }

    private void OnFilterClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: string filter })
            return;

        _selectedType = filter;
        UpdateFilterStyles();
        ApplyFilter();
    }

    private void UpdateFilterStyles()
    {
        SetFilterStyle(AllPlacesFilter, "All");
        SetFilterStyle(CraftShopsFilter, "Крафтова крамниця");
        SetFilterStyle(StudiosFilter, "Творча студія");
        SetFilterStyle(WorkshopsFilter, "Майстер-клас");
    }

    private void SetFilterStyle(Button button, string filter)
    {
        var isSelected = _selectedType == filter;
        button.BackgroundColor = isSelected
            ? Color.FromArgb("#1B4332")
            : Color.FromArgb("#FFFFFF");
        button.TextColor = isSelected
            ? Color.FromArgb("#FFFFFF")
            : Color.FromArgb("#1B4332");
        button.FontAttributes = isSelected ? FontAttributes.Bold : FontAttributes.None;
    }

    private void ApplyFilter()
    {
        var places = _selectedType == "All"
            ? _allPlaces
            : _allPlaces.Where(place => place.Type == _selectedType).ToList();
        CraftPlacesCollectionView.ItemsSource = places;
        var rowCount = (int)Math.Ceiling(places.Count / 3d);
        CraftPlacesCollectionView.HeightRequest = Math.Max(150, rowCount * 330);

        _mapReady = false;
        _pendingLocationFocus = null;
        CraftMapWebView.Source = new HtmlWebViewSource
        {
            Html = LeafletMapHtmlBuilder.Build(places.Select(place =>
                new LeafletMapPin(
                    place.Title,
                    place.Address,
                    place.ScheduleInfo,
                    place.Latitude,
                    place.Longitude,
                    place.Type == "Майстер-клас")).ToList())
        };
    }

    private void OnMapNavigated(object? sender, WebNavigatedEventArgs e)
    {
        _mapReady = e.Result == WebNavigationResult.Success;
        if (_mapReady && _pendingLocationFocus is { } location)
        {
            _pendingLocationFocus = null;
            _ = FocusLocationAsync(location);
        }
    }

    private async void OnShowOnMapClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: CraftPlaceDto place })
            return;

        if (!_mapReady)
        {
            _pendingLocationFocus = place;
            return;
        }

        await FocusLocationAsync(place);
    }

    private Task<string> FocusLocationAsync(CraftPlaceDto place)
    {
        var latitude = place.Latitude.ToString("R", CultureInfo.InvariantCulture);
        var longitude = place.Longitude.ToString("R", CultureInfo.InvariantCulture);
        return CraftMapWebView.EvaluateJavaScriptAsync(
            $"focusLocation({latitude}, {longitude})");
    }
}
