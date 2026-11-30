using HobbyPlatform.Client.Helpers;

namespace HobbyPlatform.Client.Views.Controls;

public partial class EmptyStateView : ContentView
{
    public static readonly BindableProperty MessageProperty = BindableProperty.Create(
        nameof(Message), typeof(string), typeof(EmptyStateView), "Тут поки немає записів",
        propertyChanged: (bindable, _, value) =>
            ((EmptyStateView)bindable).MessageLabel.Text = (string?)value);

    public static readonly BindableProperty ActionTextProperty = BindableProperty.Create(
        nameof(ActionText), typeof(string), typeof(EmptyStateView), string.Empty,
        propertyChanged: (bindable, _, value) =>
        {
            var view = (EmptyStateView)bindable;
            view.ActionButton.Text = (string?)value;
            view.ActionButton.IsVisible = !string.IsNullOrWhiteSpace((string?)value);
        });

    public EmptyStateView()
    {
        InitializeComponent();
        AnimationHelper.AttachPressAnimations(this);
    }

    public string Message
    {
        get => (string)GetValue(MessageProperty);
        set => SetValue(MessageProperty, value);
    }

    public string ActionText
    {
        get => (string)GetValue(ActionTextProperty);
        set => SetValue(ActionTextProperty, value);
    }

    public event EventHandler? ActionClicked;

    private void OnActionClicked(object? sender, EventArgs e) =>
        ActionClicked?.Invoke(this, e);
}
