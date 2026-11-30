using HobbyPlatform.Client.Services;
using HobbyPlatform.Client.Helpers;
using HobbyPlatform.Shared.Dtos.Community;
using HobbyPlatform.Shared.Entities;

namespace HobbyPlatform.Client.Views;

public partial class CommunityPage : ContentPage
{
    private readonly AuthService _auth;
    private readonly HobbyApiService _api;
    private string? _mediaUrl;
    private string _mediaType = "Image";
    private Guid? _editingPostId;

    public CommunityPage()
    {
        InitializeComponent();
        _auth = ServiceHelper.Get<AuthService>();
        _api = ServiceHelper.Get<HobbyApiService>();
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimatePageEntryAsync(PageContent);
        await LoadPostsAsync();
        AnimationHelper.AttachPressAnimations(PageContent);
    }

    private async Task LoadPostsAsync()
    {
        var userId = _auth.CurrentUserId ?? Guid.Empty;
        PostsCollectionView.ItemsSource = await _api.GetCommunityPostsAsync(userId);
    }

    private void OnShareClicked(object? sender, EventArgs e)
    {
        _editingPostId = null;
        PostTitleEntry.Text = string.Empty;
        PostDescriptionEditor.Text = string.Empty;
        _mediaUrl = null;
        _mediaType = "Image";
        MediaStatusLabel.Text = "Медіафайл не обрано";
        CreatePostCard.IsVisible = !CreatePostCard.IsVisible;
    }

    private void OnEditPostClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not CommunityPostDto post)
            return;
        _editingPostId = post.Id;
        PostTitleEntry.Text = post.Title;
        PostDescriptionEditor.Text = post.Description;
        _mediaUrl = post.MediaUrl;
        _mediaType = NormalizeMediaType(post.MediaType, post.MediaUrl);
        MediaStatusLabel.Text = "Поточне медіафайл завантажено";
        CreatePostCard.IsVisible = true;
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

        if (_editingPostId.HasValue)
        {
            await _api.UpdateCommunityPostAsync(_editingPostId.Value, new UpdateProjectDto
            {
                UserId = userId.Value,
                Title = PostTitleEntry.Text,
                Description = PostDescriptionEditor.Text ?? string.Empty,
                MediaUrl = _mediaUrl,
                MediaType = _mediaType
            });
        }
        else
        {
        await _api.CreateCommunityPostAsync(new CreateProjectDto
        {
            UserId = userId.Value,
            Title = PostTitleEntry.Text,
            Description = PostDescriptionEditor.Text ?? string.Empty,
            MediaUrl = _mediaUrl,
            MediaType = _mediaType
        });
        }
        PostTitleEntry.Text = string.Empty;
        PostDescriptionEditor.Text = string.Empty;
        _mediaUrl = null;
        MediaStatusLabel.Text = "Медіафайл не обрано";
        CreatePostCard.IsVisible = false;
        _editingPostId = null;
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

    private async void OnAuthorTapped(object? sender, TappedEventArgs e)
    {
        if (sender is TapGestureRecognizer { CommandParameter: Guid userId } && userId != Guid.Empty)
            await Shell.Current.GoToAsync($"UserPublicProfilePage?userId={userId}");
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
        await AnimationHelper.AnimatePressAsync(button);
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

    private static string NormalizeMediaType(string? mediaType, string? mediaUrl)
    {
        if (string.Equals(mediaType, "Video", StringComparison.OrdinalIgnoreCase))
            return "Video";
        if (string.Equals(mediaType, "Image", StringComparison.OrdinalIgnoreCase))
            return "Image";
        var extension = Path.GetExtension((mediaUrl ?? string.Empty).Split('?', 2)[0]).ToLowerInvariant();
        return extension is ".mp4" or ".mov" or ".webm" or ".avi" ? "Video" : "Image";
    }
}
