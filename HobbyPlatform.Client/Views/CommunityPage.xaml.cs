using HobbyPlatform.Client.Services;
using HobbyPlatform.Client.Helpers;
using HobbyPlatform.Shared.Dtos.Community;
using HobbyPlatform.Shared.Entities;
using System.Collections.ObjectModel;

namespace HobbyPlatform.Client.Views;

public partial class CommunityPage : ContentPage
{
    private readonly AuthService _auth;
    private readonly HobbyApiService _api;
    private readonly ObservableCollection<CommunityPostDto> _posts = [];
    private string? _mediaUrl;
    private string _mediaType = "Image";
    private Guid? _editingPostId;

    public CommunityPage()
    {
        InitializeComponent();
        _auth = ServiceHelper.Get<AuthService>();
        _api = ServiceHelper.Get<HobbyApiService>();
        PostsCollectionView.ItemsSource = _posts;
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
        var posts = await _api.GetCommunityPostsAsync(userId);
        _posts.Clear();
        foreach (var post in posts)
            _posts.Add(post);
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

        var isEditing = _editingPostId.HasValue;
        if (isEditing)
        {
            var updated = await _api.UpdateCommunityPostAsync(_editingPostId!.Value, new UpdateProjectDto
            {
                UserId = userId.Value,
                Title = PostTitleEntry.Text,
                Description = PostDescriptionEditor.Text ?? string.Empty,
                MediaUrl = _mediaUrl,
                MediaType = _mediaType
            });
            if (!updated)
            {
                MediaStatusLabel.Text = "Не вдалося оновити допис.";
                return;
            }
        }
        else
        {
            var post = await _api.CreateCommunityPostAsync(new CreateProjectDto
            {
                UserId = userId.Value,
                Title = PostTitleEntry.Text,
                Description = PostDescriptionEditor.Text ?? string.Empty,
                MediaUrl = _mediaUrl,
                MediaType = _mediaType
            });
            if (post is null)
            {
                MediaStatusLabel.Text = "Не вдалося опублікувати допис.";
                return;
            }
            _posts.Insert(0, post);
        }
        PostTitleEntry.Text = string.Empty;
        PostDescriptionEditor.Text = string.Empty;
        _mediaUrl = null;
        MediaStatusLabel.Text = "Медіафайл не обрано";
        CreatePostCard.IsVisible = false;
        _editingPostId = null;
        if (isEditing)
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
            var status = await _api.ToggleCommunityLikeAsync(projectId, userId.Value);
            var index = -1;
            for (var postIndex = 0; postIndex < _posts.Count; postIndex++)
            {
                if (_posts[postIndex].Id == projectId)
                {
                    index = postIndex;
                    break;
                }
            }

            if (status is null || index < 0)
                return;

            var post = _posts[index];
            post.LikeCount = status.LikeCount;
            post.IsLiked = status.IsLiked;
            _posts[index] = post;
        }
    }

    private async void OnAuthorTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not TapGestureRecognizer { CommandParameter: Guid userId })
            return;
        if (userId == Guid.Empty)
        {
            await ActionModal.ShowAsync(
                "Профіль автора недоступний",
                "Не вдалося визначити автора цієї публікації.",
                "Зрозуміло",
                string.Empty,
                Color.FromArgb("#C86D51"));
            return;
        }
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
