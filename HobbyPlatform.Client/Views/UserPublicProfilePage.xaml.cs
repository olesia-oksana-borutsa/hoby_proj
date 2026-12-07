using HobbyPlatform.Client.Services;
using HobbyPlatform.Client.Helpers;
using HobbyPlatform.Shared.Dtos.User;
using HobbyPlatform.Shared.Dtos.Community;
using System.Diagnostics;
using System.Collections.ObjectModel;

namespace HobbyPlatform.Client.Views;

[QueryProperty(nameof(UserIdString), "userId")]
public partial class UserPublicProfilePage : ContentPage
{
    private readonly HobbyApiService _api;
    private readonly AuthService _auth;
    private readonly ObservableCollection<DirectMessageDto> _messages = [];
    private UserPublicProfileDto? _profile;
    private Guid _userId;
    private Guid? _loadedUserId;
    private bool _isLoading;

    public string UserIdString
    {
        get => _userId.ToString();
        set
        {
            _userId = Guid.TryParse(value, out var userId) ? userId : Guid.Empty;
            _loadedUserId = null;
        }
    }

    public UserPublicProfilePage()
    {
        InitializeComponent();
        _api = ServiceHelper.Get<HobbyApiService>();
        _auth = ServiceHelper.Get<AuthService>();
        BindableLayout.SetItemsSource(MessagesLayout, _messages);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await LoadProfileAsync();
        }
        catch (Exception ex)
        {
            App.LogClientException($"UserPublicProfilePage.OnAppearing ({_userId})", ex);
            Debug.WriteLine($"Unhandled error while opening public profile {_userId}: {ex}");
            ShowError("Не вдалося відкрити профіль. Спробуйте ще раз.");
        }
    }

    private async Task LoadProfileAsync()
    {
        if (_isLoading || (_loadedUserId == _userId && _userId != Guid.Empty))
            return;

        _isLoading = true;
        try
        {
            ProfileContent.IsVisible = false;
            ProfileStatusLabel.IsVisible = false;
            ProfileLoadingIndicator.IsVisible = true;
            ProfileLoadingIndicator.IsRunning = true;
            ProfileLoadingLabel.IsVisible = true;

            if (_userId == Guid.Empty)
            {
                ShowError("Профіль автора недоступний.");
                return;
            }

            var profile = await _api.GetPublicProfileAsync(
                _userId, _auth.CurrentUserId ?? Guid.Empty);
            if (profile is null)
            {
                ShowError("Не вдалося завантажити публічний профіль. Спробуйте пізніше.");
                return;
            }

            profile.CreatedCourses ??= [];
            profile.Workshops ??= [];
            profile.Posts ??= [];
            BindingContext = profile;
            FullNameLabel.Text = profile.FullName;
            InitialsLabel.Text = GetInitials(profile.FullName);
            AvatarImage.Source = GetImageSource(profile.AvatarUrl);
            BioLabel.Text = string.IsNullOrWhiteSpace(profile.Bio)
                ? "Користувач ще не додав опис."
                : profile.Bio;
            OccupationLabel.Text = string.IsNullOrWhiteSpace(profile.Occupation)
                ? "Рід занять не вказано"
                : profile.Occupation;
            LevelLabel.Text = $"Рівень {Math.Max(profile.Level, 1)}";
            XpProgress.Progress = Math.Clamp(profile.TotalXp % 100, 0, 100) / 100d;
            XpLabel.Text = $"{profile.TotalXp} XP";
            FollowersCountLabel.Text = $"{profile.FollowersCount} підписників";
            var hobbyCount = profile.CreatedCourses.Select(hobby => hobby.Id)
                .Concat(profile.Workshops.Select(hobby => hobby.Id))
                .Distinct()
                .Count();
            CoursesCountLabel.Text = $"{hobbyCount} курсів і майстер-класів";
            FollowButton.Text = profile.IsFollowedByCurrentUser
                ? "Ви підписані ✓"
                : "Підписатися на автора";
            var isOwnProfile = _auth.CurrentUserId == profile.UserId;
            FollowButton.IsVisible = !isOwnProfile;
            MessageButton.IsVisible = !isOwnProfile;
            ActionStatusLabel.IsVisible = false;
            _profile = profile;
            _loadedUserId = _userId;
            ProfileContent.IsVisible = true;
        }
        catch (Exception ex)
        {
            App.LogClientException($"UserPublicProfilePage.LoadProfileAsync ({_userId})", ex);
            Debug.WriteLine($"Failed to load public profile for {_userId}: {ex}");
            ShowError("Не вдалося завантажити профіль. Перевірте з’єднання та спробуйте ще раз.");
        }
        finally
        {
            _isLoading = false;
            ProfileLoadingIndicator.IsRunning = false;
            ProfileLoadingIndicator.IsVisible = false;
            ProfileLoadingLabel.IsVisible = false;
        }
    }

    private void ShowError(string message)
    {
        ProfileStatusLabel.Text = message;
        ProfileStatusLabel.IsVisible = true;
    }

    private async void OnCommunityPostLikeClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: CommunityPostDto post })
            return;

        var currentUserId = _auth.CurrentUserId;
        if (currentUserId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        try
        {
            var status = await _api.ToggleCommunityLikeAsync(post.Id, currentUserId.Value);
            if (status is null)
            {
                ActionStatusLabel.Text = "Не вдалося оновити вподобання допису.";
                ActionStatusLabel.IsVisible = true;
                return;
            }

            post.LikeCount = status.LikeCount;
            post.IsLiked = status.IsLiked;
            if (_profile is not null)
                BindableLayout.SetItemsSource(PostsLayout, _profile.Posts.ToList());
            ActionStatusLabel.IsVisible = false;
        }
        catch (HttpRequestException ex)
        {
            App.LogClientException($"UserPublicProfilePage.TogglePostLike ({post.Id})", ex);
            ActionStatusLabel.Text = "Не вдалося оновити вподобання. Перевірте з’єднання.";
            ActionStatusLabel.IsVisible = true;
        }
    }

    private static ImageSource? GetImageSource(string? imageUrl)
    {
        return Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri) &&
            (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                ? ImageSource.FromUri(uri)
                : null;
    }

    private async void OnFollowClicked(object? sender, EventArgs e)
    {
        if (_profile is null)
            return;
        var currentUserId = _auth.CurrentUserId;
        if (currentUserId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        FollowButton.IsEnabled = false;
        try
        {
            var result = _profile.IsFollowedByCurrentUser
                ? await _api.UnfollowUserAsync(_userId, currentUserId.Value)
                : await _api.FollowUserAsync(_userId, currentUserId.Value);
            if (result is null)
            {
                ActionStatusLabel.Text = "Не вдалося оновити підписку. Спробуйте ще раз.";
                ActionStatusLabel.IsVisible = true;
                return;
            }

            _profile.FollowersCount = result.FollowersCount;
            _profile.IsFollowedByCurrentUser = result.IsFollowedByCurrentUser;
            FollowersCountLabel.Text = $"{result.FollowersCount} підписників";
            FollowButton.Text = result.IsFollowedByCurrentUser
                ? "Ви підписані ✓"
                : "Підписатися на автора";
            ActionStatusLabel.IsVisible = false;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to update author follow status for {_userId}: {ex}");
            ActionStatusLabel.Text = "Не вдалося оновити підписку. Перевірте з’єднання.";
            ActionStatusLabel.IsVisible = true;
        }
        finally
        {
            FollowButton.IsEnabled = true;
        }
    }

    private async void OnMessageClicked(object? sender, EventArgs e)
    {
        var currentUserId = _auth.CurrentUserId;
        if (currentUserId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        ChatPanel.IsVisible = true;
        ChatStatusLabel.IsVisible = false;
        try
        {
            var messages = await _api.GetDirectMessagesAsync(_userId, currentUserId.Value);
            _messages.Clear();
            foreach (var message in messages)
                _messages.Add(message);
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to load author messages for {_userId}: {ex}");
            ChatStatusLabel.Text = "Не вдалося завантажити повідомлення.";
            ChatStatusLabel.IsVisible = true;
        }
    }

    private void OnCloseChatClicked(object? sender, EventArgs e) =>
        ChatPanel.IsVisible = false;

    private async void OnSendMessageClicked(object? sender, EventArgs e)
    {
        var currentUserId = _auth.CurrentUserId;
        var text = MessageEntry.Text?.Trim();
        if (currentUserId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (string.IsNullOrWhiteSpace(text))
            return;

        try
        {
            var message = await _api.SendDirectMessageAsync(_userId, currentUserId.Value, text);
            if (message is null)
            {
                ChatStatusLabel.Text = "Не вдалося надіслати повідомлення.";
                ChatStatusLabel.IsVisible = true;
                return;
            }

            _messages.Add(message);
            MessageEntry.Text = string.Empty;
            ChatStatusLabel.IsVisible = false;
        }
        catch (Exception ex)
        {
            Debug.WriteLine($"Failed to send author message to {_userId}: {ex}");
            ChatStatusLabel.Text = "Не вдалося надіслати повідомлення. Перевірте з’єднання.";
            ChatStatusLabel.IsVisible = true;
        }
    }

    private async void OnHobbyTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not TapGestureRecognizer { CommandParameter: Guid hobbyId } ||
            hobbyId == Guid.Empty)
            return;

        try
        {
            await Shell.Current.GoToAsync($"HobbyDetailPage?hobbyId={hobbyId}");
        }
        catch (Exception ex)
        {
            App.LogClientException($"UserPublicProfilePage.OpenHobby ({hobbyId})", ex);
            Debug.WriteLine($"Failed to open hobby {hobbyId} from public profile: {ex}");
            ActionStatusLabel.Text = "Не вдалося відкрити курс. Спробуйте ще раз.";
            ActionStatusLabel.IsVisible = true;
        }
    }

    private static string GetInitials(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return "?";

        var words = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return words.Length > 1
            ? string.Concat(char.ToUpperInvariant(words[0][0]), char.ToUpperInvariant(words[1][0]))
            : name[..Math.Min(2, name.Length)].ToUpperInvariant();
    }
}
