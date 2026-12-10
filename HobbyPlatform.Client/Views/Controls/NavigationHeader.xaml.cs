namespace HobbyPlatform.Client.Views.Controls;

public partial class NavigationHeader : ContentView
{
    public static readonly BindableProperty SelectedTabProperty =
        BindableProperty.Create(
            nameof(SelectedTab),
            typeof(string),
            typeof(NavigationHeader),
            string.Empty,
            propertyChanged: (bindable, _, _) => ((NavigationHeader)bindable).UpdateTabStyles());

    public string SelectedTab
    {
        get => (string)GetValue(SelectedTabProperty);
        set => SetValue(SelectedTabProperty, value);
    }

    public NavigationHeader()
    {
        InitializeComponent();
        UpdateTabStyles();
    }

    private void UpdateTabStyles()
    {
        if (CatalogButton is null)
            return;

        SetTabStyle(CatalogButton, "MainPage");
        SetTabStyle(CommunityButton, "CommunityPage");
        SetTabStyle(EventsButton, "HotEventsPage");
        SetTabStyle(AiAdvisorButton, "AiAdvisorPage");
        SetTabStyle(CraftMapButton, "CraftMapPage");
        SetTabStyle(ProfileButton, "ProfilePage");
    }

    private void SetTabStyle(Button button, string route)
    {
        var isSelected = SelectedTab == route;
        button.BackgroundColor = isSelected ? Color.FromArgb("#1B4332") : Color.FromArgb("#FFFFFF");
        button.TextColor = isSelected ? Color.FromArgb("#FFFFFF") : Color.FromArgb("#1B4332");
        button.FontAttributes = isSelected ? FontAttributes.Bold : FontAttributes.None;
        button.BorderWidth = isSelected ? 0 : 1;
        button.BorderColor = isSelected ? Colors.Transparent : Color.FromArgb("#D7E4DA");
        button.HeightRequest = 38;
    }

    private async void OnTabClicked(object? sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: string route })
            await Shell.Current.GoToAsync($"//{route}");
    }
}
