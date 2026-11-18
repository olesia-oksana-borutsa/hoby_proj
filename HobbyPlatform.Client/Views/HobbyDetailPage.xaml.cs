using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Entities;
using HobbyPlatform.Shared.Dtos.Hobbies;

namespace HobbyPlatform.Client.Views;

[QueryProperty(nameof(HobbyId), "hobbyId")]
public partial class HobbyDetailPage : ContentPage
{
    private readonly HobbyApiService _api;
    private readonly AuthService _auth;
    private Guid _hobbyId;
    private HobbyEntity? _hobby;
    private bool _isSubscribed;
    private string? _finalMediaUrl;
    private string? _finalMediaType;

    public string HobbyId
    {
        set
        {
            if (Guid.TryParse(value, out var id))
            {
                _hobbyId = id;
                _ = LoadAsync();
            }
        }
    }

    public HobbyDetailPage()
    {
        InitializeComponent();
        _api = ServiceHelper.Get<HobbyApiService>();
        _auth = ServiceHelper.Get<AuthService>();
    }

    private async Task LoadAsync()
    {
        var userId = _auth.CurrentUserId ?? Guid.Empty;
        var details = await _api.GetHobbyDetailsAsync(_hobbyId, userId);
        if (details is null)
            return;
        _hobby = details.Hobby;
        _isSubscribed = details.IsSubscribed;

        TitleLabel.Text = _hobby.Title;
        DescriptionLabel.Text = _hobby.Description;
        CategoryLabel.Text = _hobby.Category;
        DifficultyLabel.Text = _hobby.Difficulty;
        AuthorLabel.Text = $"Автор: {details.AuthorName ?? "Не вказано"}";
        RatingLabel.Text = $"Рейтинг: {details.AverageRating:0.0} ★";
        FavoriteButton.Text = details.IsFavorite ? "♥ В обраному" : "♡ В обране";
        CoverImage.Source = string.IsNullOrWhiteSpace(_hobby.CoverImageUrl)
            ? (_hobby.ImageUrl is null ? null : ImageSource.FromUri(new Uri(_hobby.ImageUrl)))
            : ImageSource.FromUri(new Uri(_hobby.CoverImageUrl));
        EditButton.IsVisible = _auth.CurrentUserId == _hobby.AuthorId;
        StepsCollectionView.ItemsSource = _hobby.Tasks;
        SubscribeButton.Text = _auth.CurrentUserId == _hobby.AuthorId
            ? "Ви є автором курсу"
            : "Зголоситися / Підписатися на курс";
        SubscribeButton.IsEnabled = _auth.CurrentUserId != _hobby.AuthorId && !_isSubscribed;
        if (_isSubscribed)
            SubscribeButton.Text = "Ви підписані на курс";
        FinalReportBlock.IsVisible = details.IsCompleted && _isSubscribed;

        CommentsCollectionView.ItemsSource = await _api.GetCommentsAsync(_hobbyId);
    }

    private async void OnSubscribeClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (await _api.SubscribeAsync(_hobbyId, userId.Value))
            await LoadAsync();
    }

    private async void OnCommentClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (string.IsNullOrWhiteSpace(CommentEditor.Text))
            return;

        await _api.AddCommentAsync(_hobbyId, new HobbyCommentDto
        {
            UserId = userId.Value,
            AuthorName = _auth.CurrentFullName,
            Text = CommentEditor.Text,
            IsQuestionToAuthor = QuestionCheckBox.IsChecked
        });
        CommentEditor.Text = string.Empty;
        CommentsCollectionView.ItemsSource = await _api.GetCommentsAsync(_hobbyId);
    }

    private async void OnEditClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync($"CourseEditorPage?hobbyId={_hobbyId}");
    }

    private async void OnFavoriteClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (await _api.ToggleFavoriteAsync(_hobbyId, userId.Value))
            await LoadAsync();
    }

    private async void OnRatingClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        if (sender is not Button button || !int.TryParse(button.Text, out var rating))
            return;
        var average = await _api.RateHobbyAsync(_hobbyId, userId.Value, rating);
        if (average.HasValue)
            RatingLabel.Text = $"Рейтинг: {average.Value:0.0} ★";
    }

    private async void OnFinalMediaClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Фото або відео фінальної роботи",
            FileTypes = new FilePickerFileType(new Dictionary<DevicePlatform, IEnumerable<string>>
            {
                [DevicePlatform.Android] = ["image/*", "video/*"],
                [DevicePlatform.iOS] = ["public.image", "public.movie"],
                [DevicePlatform.MacCatalyst] = ["public.image", "public.movie"],
                [DevicePlatform.WinUI] = [".jpg", ".jpeg", ".png", ".mp4", ".mov"]
            })
        });
        if (file is null)
            return;
        var media = await _api.UploadMediaAsync(userId.Value, file, "Фінальна робота");
        if (media is null)
            return;
        _finalMediaUrl = media.Url;
        _finalMediaType = media.MediaType;
    }

    private async void OnFinalReportClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null || string.IsNullOrWhiteSpace(FinalReportEditor.Text))
            return;
        await _api.AddCommentAsync(_hobbyId, new HobbyCommentDto
        {
            UserId = userId.Value,
            AuthorName = _auth.CurrentFullName,
            Text = FinalReportEditor.Text,
            MediaUrl = _finalMediaUrl,
            MediaType = _finalMediaType,
            IsFinalReport = true
        });
        FinalReportEditor.Text = string.Empty;
        CommentsCollectionView.ItemsSource = await _api.GetCommentsAsync(_hobbyId);
    }

    private async void OnEditCommentClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.BindingContext is not HobbyCommentEntity comment)
            return;
        var userId = _auth.CurrentUserId;
        if (userId is null || comment.UserId != userId.Value)
        {
            await DisplayAlertAsync("Редагування недоступне", "Редагувати можна лише власний коментар.", "OK");
            return;
        }
        var text = await DisplayPromptAsync("Редагувати коментар", "Новий текст", initialValue: comment.Text);
        if (string.IsNullOrWhiteSpace(text))
            return;
        await _api.UpdateCommentAsync(comment.Id, new UpdateCommentDto
        {
            UserId = userId.Value,
            Text = text,
            IsQuestionToAuthor = comment.IsQuestionToAuthor,
            MediaUrl = comment.MediaUrl,
            MediaType = comment.MediaType
        });
        CommentsCollectionView.ItemsSource = await _api.GetCommentsAsync(_hobbyId);
    }

    private async void OnStepChecked(object? sender, CheckedChangedEventArgs e)
    {
        if (!_isSubscribed)
        {
            if (sender is CheckBox lockedCheckBox)
                lockedCheckBox.IsChecked = false;
            await DisplayAlertAsync("Потрібна підписка", "Підпишіться на курс, щоб виконувати завдання та отримувати XP.", "OK");
            return;
        }
        if (!e.Value || sender is not CheckBox checkBox || checkBox.BindingContext is not TaskEntity task)
            return;
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            checkBox.IsChecked = false;
            AppNavigator.ShowLogin();
            return;
        }
        if (await _api.CompleteTaskAsync(task.Id, userId.Value))
            await LoadAsync();
        else
            await DisplayAlertAsync("Помилка", "Бали за це завдання вже отримано або підписка відсутня.", "OK");
    }
}
