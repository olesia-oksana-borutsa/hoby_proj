using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Dtos.Community;
using HobbyPlatform.Shared.Entities;

namespace HobbyPlatform.Client.Views;

public partial class CommunityPage : ContentPage
{
    private readonly AuthService _auth;
    private readonly HobbyApiService _api;
    private string? _mediaUrl;
    private string _mediaType = "Image";

    public CommunityPage()
    {
        InitializeComponent();
        _auth = ServiceHelper.Get<AuthService>();
        _api = ServiceHelper.Get<HobbyApiService>();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await LoadPostsAsync();
    }

    private async Task LoadPostsAsync()
    {
        var userId = _auth.CurrentUserId ?? Guid.Empty;
        PostsCollectionView.ItemsSource = await _api.GetCommunityPostsAsync(userId);
    }

    private void OnShareClicked(object? sender, EventArgs e)
    {
        CreatePostCard.IsVisible = !CreatePostCard.IsVisible;
    }

    private async void OnPickPhotoClicked(object? sender, EventArgs e) =>
        await PickMediaAsync(false);

    private async void OnPickVideoClicked(object? sender, EventArgs e) =>
        await PickMediaAsync(true);

    private async Task PickMediaAsync(bool video)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = video ? "Оберіть відео" : "Оберіть фото",
            FileTypes = video ? FilePickerFileType.Videos : FilePickerFileType.Images
        });
        if (file is null)
            return;
        var media = await _api.UploadMediaAsync(userId.Value, file, PostTitleEntry.Text);
        if (media is null)
        {
            MediaStatusLabel.Text = "Не вдалося завантажити медіафайл";
            return;
        }
        _mediaUrl = media.Url;
        _mediaType = video ? "Video" : "Image";
        MediaStatusLabel.Text = "Медіафайл завантажено";
    }

    private async void OnPublishClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (string.IsNullOrWhiteSpace(PostTitleEntry.Text) ||
            string.IsNullOrWhiteSpace(_mediaUrl))
            return;

        await _api.CreateCommunityPostAsync(new CreateProjectDto
        {
            UserId = userId.Value,
            Title = PostTitleEntry.Text,
            Description = PostDescriptionEditor.Text ?? string.Empty,
            MediaUrl = _mediaUrl,
            MediaType = _mediaType
        });
        PostTitleEntry.Text = string.Empty;
        PostDescriptionEditor.Text = string.Empty;
        _mediaUrl = null;
        MediaStatusLabel.Text = "Медіафайл не обрано";
        CreatePostCard.IsVisible = false;
        await LoadPostsAsync();
    }

    private async void OnLikeClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (sender is Button button && button.CommandParameter is Guid projectId)
        {
            await _api.ToggleCommunityLikeAsync(projectId, userId.Value);
            await LoadPostsAsync();
        }
    }

    private async void OnCommentClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (sender is not Button button ||
            button.CommandParameter is not Guid projectId ||
            button.Parent is not Grid grid)
            return;
        var entry = grid.Children.OfType<Entry>().FirstOrDefault();
        if (entry is null || string.IsNullOrWhiteSpace(entry.Text))
            return;

        await _api.AddCommunityCommentAsync(projectId, new CreateProjectCommentDto
        {
            UserId = userId.Value,
            AuthorName = _auth.CurrentFullName,
            Text = entry.Text
        });
        await LoadPostsAsync();
    }
}
