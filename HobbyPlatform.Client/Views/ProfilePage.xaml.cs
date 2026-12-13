using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Dtos.User;
using HobbyPlatform.Shared.Dtos.Community;
using HobbyPlatform.Shared.Dtos.Hobbies;
using HobbyPlatform.Shared.Entities;
using HobbyPlatform.Client.Helpers;

namespace HobbyPlatform.Client.Views;

public partial class ProfilePage : ContentPage
{
    private readonly AuthService _auth;
    private readonly HobbyApiService _api;
    private bool _isEditing;
    private UserEntity? _profile;
    private string? _avatarPath;
    private List<CommunityPostDto> _communityPosts = [];
    private ProfileDraft _draft = new();

    public ProfilePage()
    {
        InitializeComponent();
        _auth = ServiceHelper.Get<AuthService>();
        _api = ServiceHelper.Get<HobbyApiService>();
        ApplyEditMode(false);
        SetActiveProfileTab(CoursesTabButton);
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        await AnimationHelper.AnimatePageEntryAsync(PageContent);
        if (_isEditing)
            return;

        await LoadProfileAsync();
        AnimationHelper.AttachPressAnimations(PageContent);
    }

    private void OnEditToggleClicked(object? sender, EventArgs e)
    {
        if (_isEditing)
        {
            RestoreDraft();
            ApplyEditMode(false);
            StatusLabel.IsVisible = false;
            return;
        }

        CaptureDraft();
        ApplyEditMode(true);
    }

    private void OnCancelClicked(object? sender, EventArgs e)
    {
        RestoreDraft();
        ApplyEditMode(false);
        StatusLabel.IsVisible = false;
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        var fullName = NameEntry.Text?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(fullName))
        {
            ShowStatus("Ім'я та прізвище не можуть бути порожніми.", false);
            return;
        }

        SaveButton.IsEnabled = false;
        EditToggleButton.IsEnabled = false;
        try
        {
            var (profile, error) = await _api.UpdateProfileAsync(userId.Value, new UpdateProfileDto
            {
                FullName = fullName,
                PhoneNumber = PhoneEntry.Text,
                Occupation = OccupationEntry.Text,
                Experience = ExperienceEntry.Text,
                Bio = BioEditor.Text,
                AvatarUrl = _avatarPath
            });

            if (error is not null || profile is null)
            {
                ShowStatus(error ?? "Не вдалося зберегти профіль.", false);
                return;
            }

            _auth.UpdateCachedName(profile.FullName);
            ApplyProfile(profile);
            ApplyEditMode(false);
            ShowStatus("Зміни збережено.", true);
        }
        catch
        {
            ShowStatus("Немає з'єднання з API.", false);
        }
        finally
        {
            SaveButton.IsEnabled = true;
            EditToggleButton.IsEnabled = true;
        }
    }

    private async void OnAvatarTapped(object? sender, TappedEventArgs e)
    {
        if (!_isEditing)
            return;

        try
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Оберіть фото профілю",
                FileTypes = FilePickerFileType.Images
            });

            if (file is null)
                return;
            var userId = _auth.CurrentUserId;
            if (userId is null)
            {
                AppNavigator.ShowLogin();
                return;
            }

            var avatarUrl = await _api.UploadAvatarAsync(userId.Value, file);
            if (string.IsNullOrWhiteSpace(avatarUrl))
            {
                ShowStatus("Не вдалося завантажити аватар через Cloudinary.", false);
                return;
            }

            _avatarPath = avatarUrl;
            ShowAvatar(avatarUrl, NameEntry.Text);
        }
        catch
        {
            ShowStatus("Не вдалося відкрити зображення.", false);
        }
    }

    private async void OnCreateCourseClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("CourseEditorPage");
    }

    private async void OnAddMediaClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Оберіть фото або відео",
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                [DevicePlatform.Android] = ["image/*", "video/*"],
                [DevicePlatform.iOS] = ["public.image", "public.movie"],
                [DevicePlatform.MacCatalyst] = ["public.image", "public.movie"],
                [DevicePlatform.WinUI] = [".jpg", ".jpeg", ".png", ".gif", ".mp4", ".mov"]
            })
        });
        if (file is null)
            return;

        MediaUploadIndicator.IsVisible = true;
        MediaUploadIndicator.IsRunning = true;
        try
        {
            var media = await _api.UploadMediaAsync(userId.Value, file);
            if (media is null)
            {
                ShowStatus("Сервер не повернув інформацію про завантажений медіафайл.", false);
                return;
            }
            await LoadGalleryAsync();
        }
        catch (InvalidOperationException ex)
        {
            ShowStatus(ex.Message, false);
        }
        catch (HttpRequestException ex)
        {
            ShowStatus($"Не вдалося підключитися до API: {ex.Message}", false);
        }
        finally
        {
            MediaUploadIndicator.IsRunning = false;
            MediaUploadIndicator.IsVisible = false;
        }
    }

    private async void OnDeleteMediaClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not Guid mediaId)
            return;
        if (!await _api.DeleteMediaAsync(mediaId))
        {
            ShowStatus("Не вдалося видалити медіафайл.", false);
            return;
        }
        await LoadGalleryAsync();
    }

    private async Task LoadGalleryAsync()
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;
        GalleryCollectionView.ItemsSource = await _api.GetUserMediaAsync(userId.Value);
    }

    private async Task LoadCourseSectionsAsync()
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;

        var stats = await _api.GetProgressStatsAsync(userId.Value);
        if (stats is not null)
        {
            StatsTasksLabel.Text = stats.CompletedTasks.ToString();
            LevelLabel.Text = $"Рівень {Math.Max(stats.Level, 1)}";
            XpProgress.Progress = stats.ProgressToNextLevel;
            XpLabel.Text = $"{stats.TotalXp} XP";
        }

        await LoadCreatedActivitiesAsync(userId.Value);
        var subscribed = await _api.GetSubscribedHobbiesAsync(userId.Value);
        SubscribedCoursesCollectionView.ItemsSource = subscribed;
        SubscribedTabCollectionView.ItemsSource = subscribed;
        FavoriteCoursesCollectionView.ItemsSource = await _api.GetFavoriteHobbiesAsync(userId.Value);
        _communityPosts = await _api.GetUserCommunityPostsAsync(userId.Value, userId.Value);
        CommunityPostsCollectionView.ItemsSource = _communityPosts;
        PromoCodesCollectionView.ItemsSource = await _api.GetUserPromoCodesAsync(userId.Value);
    }

    private async Task LoadCreatedActivitiesAsync(Guid userId)
    {
        var created = await _api.GetCreatedHobbiesAsync(userId);
        var courses = created.Where(h => h.IsCourse).ToList();
        var workshops = created
            .Where(h => h.IsWorkshop || (!h.IsCourse && h.StartDate.HasValue))
            .ToList();

        CreatedCoursesCollectionView.ItemsSource = null;
        WorkshopCoursesCollectionView.ItemsSource = null;
        CreatedCoursesCollectionView.ItemsSource = courses;
        WorkshopCoursesCollectionView.ItemsSource = workshops;
    }

    private async void OnProfileTabCourses(object? sender, EventArgs e)
    {
        SetActiveProfileTab(CoursesTabButton);
        CourseTabBlock.IsVisible = true;
        WorkshopTabBlock.IsVisible = false;
        CommunityPostsTabBlock.IsVisible = false;
        GalleryTabBlock.IsVisible = false;
        SubscribedTabBlock.IsVisible = false;
        if (_auth.CurrentUserId is { } userId)
            await LoadCreatedActivitiesAsync(userId);
    }

    private async void OnProfileTabWorkshops(object? sender, EventArgs e)
    {
        SetActiveProfileTab(WorkshopsTabButton);
        CourseTabBlock.IsVisible = false;
        WorkshopTabBlock.IsVisible = true;
        CommunityPostsTabBlock.IsVisible = false;
        GalleryTabBlock.IsVisible = false;
        SubscribedTabBlock.IsVisible = false;
        if (_auth.CurrentUserId is { } userId)
            await LoadCreatedActivitiesAsync(userId);
    }

    private void OnProfileTabPosts(object? sender, EventArgs e)
    {
        SetActiveProfileTab(PostsTabButton);
        CourseTabBlock.IsVisible = false;
        WorkshopTabBlock.IsVisible = false;
        CommunityPostsTabBlock.IsVisible = true;
        GalleryTabBlock.IsVisible = false;
        SubscribedTabBlock.IsVisible = false;
    }

    private void OnProfileTabGallery(object? sender, EventArgs e)
    {
        SetActiveProfileTab(GalleryTabButton);
        CourseTabBlock.IsVisible = false;
        WorkshopTabBlock.IsVisible = false;
        CommunityPostsTabBlock.IsVisible = false;
        GalleryTabBlock.IsVisible = true;
        SubscribedTabBlock.IsVisible = false;
    }

    private void OnProfileTabSubscribed(object? sender, EventArgs e)
    {
        SetActiveProfileTab(SubscribedTabButton);
        CourseTabBlock.IsVisible = false;
        WorkshopTabBlock.IsVisible = false;
        CommunityPostsTabBlock.IsVisible = false;
        GalleryTabBlock.IsVisible = false;
        SubscribedTabBlock.IsVisible = true;
    }

    private void SetActiveProfileTab(Button activeButton)
    {
        Button[] tabButtons =
        [
            CoursesTabButton,
            WorkshopsTabButton,
            PostsTabButton,
            GalleryTabButton,
            SubscribedTabButton
        ];

        foreach (var button in tabButtons)
        {
            var isActive = button == activeButton;
            button.BackgroundColor = Color.FromArgb(isActive ? "#1B4332" : "#FFFFFF");
            button.TextColor = Color.FromArgb(isActive ? "#FFFFFF" : "#1B4332");
        }
    }

    private async void OnSubscribedHobbyTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Grid grid || grid.BindingContext is not SubscribedHobbyDto subscribed)
            return;
        await AnimationHelper.AnimatePressAsync(grid);
        await Shell.Current.GoToAsync($"HobbyDetailPage?hobbyId={subscribed.Hobby.Id}");
    }

    private async void OnHobbyCardTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Grid grid || grid.BindingContext is not HobbyEntity hobby)
            return;
        await AnimationHelper.AnimatePressAsync(grid);
        await Shell.Current.GoToAsync($"HobbyDetailPage?hobbyId={hobby.Id}");
    }

    private async void OnBrowseCoursesClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//MainPage");
    }

    private async void OnOpenCommunityClicked(object? sender, EventArgs e) =>
        await Shell.Current.GoToAsync("//CommunityPage");

    private async void OnCopyPromoClicked(object? sender, EventArgs e)
    {
        if (sender is Button button && button.CommandParameter is string code)
        {
            await Clipboard.Default.SetTextAsync(code);
            ShowStatus("Промокод скопійовано.", true);
        }
    }

    private async void OnEditCreatedCourseClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not Guid hobbyId)
            return;
        await Shell.Current.GoToAsync($"CourseEditorPage?hobbyId={hobbyId}");
    }

    private async void OnEditCommunityPostClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not CommunityPostDto post)
            return;
        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;

        var title = await DisplayPromptAsync("Редагувати допис", "Назва", initialValue: post.Title);
        if (string.IsNullOrWhiteSpace(title))
            return;
        var description = await DisplayPromptAsync("Редагувати допис", "Опис", initialValue: post.Description);

        var replaceMedia = await DisplayAlertAsync(
            "Медіафайл",
            "Замінити фото або відео допису?",
            "Замінити",
            "Залишити");
        var mediaUrl = post.MediaUrl;
        var mediaType = post.MediaType;
        if (replaceMedia)
        {
            var file = await FilePicker.Default.PickAsync(new PickOptions
            {
                PickerTitle = "Оберіть нове фото або відео",
                FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
                {
                    [DevicePlatform.Android] = ["image/*", "video/*"],
                    [DevicePlatform.iOS] = ["public.image", "public.movie"],
                    [DevicePlatform.MacCatalyst] = ["public.image", "public.movie"],
                    [DevicePlatform.WinUI] = [".jpg", ".jpeg", ".png", ".gif", ".mp4", ".mov", ".webm"]
                })
            });
            if (file is not null)
            {
                var media = await _api.UploadMediaAsync(userId.Value, file, title);
                if (media is not null)
                {
                    mediaUrl = media.Url;
                    mediaType = media.MediaType;
                }
            }
        }

        await _api.UpdateCommunityPostAsync(post.Id, new UpdateProjectDto
        {
            UserId = userId.Value,
            Title = title,
            Description = description ?? string.Empty,
            MediaUrl = mediaUrl,
            MediaType = mediaType
        });
        await LoadCourseSectionsAsync();
    }

    private async void OnCommunityPostLikeClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: CommunityPostDto post })
            return;

        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        try
        {
            var status = await _api.ToggleCommunityLikeAsync(post.Id, userId.Value);
            if (status is null)
            {
                ShowStatus("Не вдалося оновити вподобання допису.", false);
                return;
            }

            var index = _communityPosts.FindIndex(item => item.Id == post.Id);
            if (index < 0)
                return;

            post.LikeCount = status.LikeCount;
            post.IsLiked = status.IsLiked;
            _communityPosts[index] = post;
            CommunityPostsCollectionView.ItemsSource = null;
            CommunityPostsCollectionView.ItemsSource = _communityPosts;
        }
        catch (HttpRequestException ex)
        {
            ShowStatus($"Не вдалося оновити вподобання: {ex.Message}", false);
        }
    }

    private async void OnLogoutClicked(object? sender, EventArgs e)
    {
        var confirmed = await LogoutModal.ShowAsync(
            "Вихід з акаунта",
            "Ви впевнені, що хочете завершити сеанс?",
            "Вийти",
            "Залишитися",
            Color.FromArgb("#C86D51"));
        if (!confirmed)
            return;

        await _auth.LogoutAsync();
        AppNavigator.ShowLogin();
    }

    private async Task LoadProfileAsync()
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        ApplyProfile(new UserEntity
        {
            FullName = _auth.CurrentFullName,
            Email = _auth.CurrentEmail
        });

        try
        {
            var profile = await _api.GetProfileAsync(userId.Value);
            if (profile is null)
            {
                ShowStatus("Не вдалося завантажити профіль з сервера.", false);
                return;
            }

            ApplyProfile(profile);
            await LoadGalleryAsync();
            await LoadCourseSectionsAsync();
            StatusLabel.IsVisible = false;
        }
        catch
        {
            ShowStatus("Немає з'єднання з API. Показано збережений сеанс.", false);
        }
    }

    private void ApplyProfile(UserEntity profile)
    {
        _profile = profile;
        _avatarPath = profile.AvatarUrl;
        _auth.UpdateCachedName(profile.FullName);

        NameEntry.Text = profile.FullName;
        OccupationEntry.Text = profile.Occupation;
        PhoneEntry.Text = profile.PhoneNumber;
        ExperienceEntry.Text = profile.Experience;
        BioEditor.Text = profile.Bio;

        PhoneLabel.Text = Shown(profile.PhoneNumber);
        BioLabel.Text = Shown(profile.Bio);
        ExperienceLabel.Text = Shown(profile.Experience);

        HeaderNameLabel.Text = string.IsNullOrWhiteSpace(profile.FullName) ? "Без імені" : profile.FullName;
        ProfileEmailLabel.Text = string.IsNullOrWhiteSpace(profile.Email) ? "Електронну пошту не вказано" : profile.Email;
        HeaderOccupationLabel.Text = Shown(profile.Occupation);
        LevelLabel.Text = $"Рівень {Math.Max(profile.Level, 1)}";

        var intoLevel = Math.Clamp(profile.TotalXp % 100, 0, 100);
        XpProgress.Progress = intoLevel / 100d;
        XpLabel.Text = $"{profile.TotalXp} XP";
        ShowAvatar(profile.AvatarUrl, profile.FullName);
    }

    private void ShowAvatar(string? path, string? name)
    {
        AvatarInitials.Text = Initials(name);
        var hasImage = !string.IsNullOrWhiteSpace(path) &&
                       (File.Exists(path) || path.StartsWith("http", StringComparison.OrdinalIgnoreCase));

        AvatarImage.IsVisible = hasImage;
        AvatarInitials.IsVisible = !hasImage;
        if (!hasImage)
        {
            AvatarImage.Source = null;
            return;
        }

        AvatarImage.Source = path!.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? ImageSource.FromUri(new Uri(path))
            : ImageSource.FromFile(path);
    }

    private void ApplyEditMode(bool editing)
    {
        _isEditing = editing;
        EditToggleButton.Text = editing ? "⚙️" : "Редагувати";
        AvatarHint.IsVisible = editing;

        HeaderNameLabel.IsVisible = !editing;
        HeaderOccupationLabel.IsVisible = !editing;
        PhoneLabel.IsVisible = !editing;
        BioLabel.IsVisible = !editing;
        ExperienceLabel.IsVisible = !editing;

        NameEntry.IsVisible = editing;
        OccupationEntry.IsVisible = editing;
        PhoneEntry.IsVisible = editing;
        BioEditor.IsVisible = editing;
        ExperienceEntry.IsVisible = editing;

        LogoutButton.IsVisible = !editing;
        EditActions.IsVisible = editing;
    }

    private void CaptureDraft()
    {
        _draft = new ProfileDraft
        {
            FullName = NameEntry.Text ?? string.Empty,
            Occupation = OccupationEntry.Text ?? string.Empty,
            Phone = PhoneEntry.Text ?? string.Empty,
            Bio = BioEditor.Text ?? string.Empty,
            Experience = ExperienceEntry.Text ?? string.Empty,
            AvatarPath = _avatarPath
        };
    }

    private void RestoreDraft()
    {
        NameEntry.Text = _draft.FullName;
        OccupationEntry.Text = _draft.Occupation;
        PhoneEntry.Text = _draft.Phone;
        BioEditor.Text = _draft.Bio;
        ExperienceEntry.Text = _draft.Experience;
        _avatarPath = _draft.AvatarPath;

        if (_profile is not null)
        {
            _profile.AvatarUrl = _draft.AvatarPath;
            ShowAvatar(_draft.AvatarPath, _profile.FullName);
            HeaderNameLabel.Text = string.IsNullOrWhiteSpace(_profile.FullName) ? "Без імені" : _profile.FullName;
            HeaderOccupationLabel.Text = Shown(_profile.Occupation);
        }
    }

    private void ShowStatus(string message, bool success)
    {
        StatusLabel.Text = message;
        StatusLabel.TextColor = Color.FromArgb(success ? "#1B4332" : "#C44536");
        StatusLabel.IsVisible = true;
    }

    private static string Shown(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "Не вказано" : value.Trim();

    private static string Initials(string? name)
    {
        var parts = (name ?? string.Empty)
            .Split(' ', StringSplitOptions.RemoveEmptyEntries);

        if (parts.Length == 0)
            return "?";

        if (parts.Length == 1)
            return parts[0][..1].ToUpperInvariant();

        return string.Concat(parts[0][0], parts[1][0]).ToUpperInvariant();
    }

    private sealed class ProfileDraft
    {
        public string FullName { get; init; } = string.Empty;
        public string Occupation { get; init; } = string.Empty;
        public string Phone { get; init; } = string.Empty;
        public string Bio { get; init; } = string.Empty;
        public string Experience { get; init; } = string.Empty;
        public string? AvatarPath { get; init; }
    }
}
