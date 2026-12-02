namespace HobbyPlatform.Client.Views.Controls;

public partial class ConfirmationModal : ContentView
{
    private TaskCompletionSource<bool>? _completionSource;

    public ConfirmationModal()
    {
        InitializeComponent();
    }

    public Task<bool> ShowAsync(
        string title,
        string message,
        string primaryText,
        string secondaryText,
        Color primaryColor,
        Color? secondaryColor = null)
    {
        if (_completionSource is not null)
            throw new InvalidOperationException("A modal is already open.");

        TitleLabel.Text = title;
        MessageLabel.Text = message;
        PrimaryButton.Text = primaryText;
        PrimaryButton.BackgroundColor = primaryColor;
        SecondaryButton.Text = secondaryText;
        SecondaryButton.BackgroundColor = secondaryColor ?? Color.FromArgb("#1B4332");
        SecondaryButton.IsVisible = !string.IsNullOrWhiteSpace(secondaryText);
        Grid.SetColumnSpan(PrimaryButton, SecondaryButton.IsVisible ? 1 : 2);
        _completionSource = new TaskCompletionSource<bool>();
        IsVisible = true;
        return _completionSource.Task;
    }

    private void OnPrimaryClicked(object? sender, EventArgs e) => Close(true);

    private void OnSecondaryClicked(object? sender, EventArgs e) => Close(false);

    private void Close(bool result)
    {
        IsVisible = false;
        _completionSource?.TrySetResult(result);
        _completionSource = null;
    }
}
