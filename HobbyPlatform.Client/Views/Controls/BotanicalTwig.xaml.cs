namespace HobbyPlatform.Client.Views.Controls;

public partial class BotanicalTwig : ContentView
{
    public static readonly BindableProperty TintProperty =
        BindableProperty.Create(
            nameof(Tint),
            typeof(Brush),
            typeof(BotanicalTwig),
            new SolidColorBrush(Color.FromArgb("#2D6A4F")));

    public Brush Tint
    {
        get => (Brush)GetValue(TintProperty);
        set => SetValue(TintProperty, value);
    }

    public BotanicalTwig()
    {
        InitializeComponent();
    }
}
