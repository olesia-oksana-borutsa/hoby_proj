using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Entities;
using HobbyPlatform.Shared.Dtos.Hobbies;
using HobbyPlatform.Client.Helpers;
using System.Diagnostics;
using System.Globalization;
using System.Text.Json;

namespace HobbyPlatform.Client.Views;

[QueryProperty(nameof(HobbyId), "hobbyId")]
public partial class HobbyDetailPage : ContentPage
{
    private readonly HobbyApiService _api;
    private readonly AuthService _auth;
    private Guid _hobbyId;
    private HobbyEntity? _hobby;
    private bool _isSubscribed;
    private int _totalTaskCount;
    private readonly HashSet<Guid> _pendingTaskIds = [];
    private string? _finalMediaUrl;
    private string? _finalMediaType;
    private int _promoDiscount;
    private decimal _basePrice;
    private string? _appliedPromoCode;
    private List<HobbyCommentEntity> _rootComments = [];
    private List<HobbyLocationDto> _locations = [];
    private HobbyCommentEntity? _replyToComment;
    private bool _mapReady;
    private HobbyLocationDto? _pendingLocationFocus;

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
        LocationsMapWebView.Navigated += OnLocationsMapNavigated;
    }

    protected override async void OnAppearing()
    {
        base.OnAppearing();
        try
        {
            await AnimationHelper.AnimatePageEntryAsync(PageContent);
            AnimationHelper.AttachPressAnimations(PageContent);
        }
        catch (Exception ex)
        {
            App.LogClientException($"HobbyDetailPage.OnAppearing ({_hobbyId})", ex);
            Debug.WriteLine($"Failed to animate hobby details page: {ex}");
            await ShowPageWarningAsync("Помилка сторінки курсу", ex.Message);
        }
    }

    private async Task LoadAsync()
    {
        try
        {
            await LoadHobbyDetailsCoreAsync();
        }
        catch (HttpRequestException ex)
        {
            await ShowPageWarningAsync("Не вдалося завантажити курс", ex.Message);
        }
        catch (TaskCanceledException)
        {
            await ShowPageWarningAsync(
                "Не вдалося завантажити курс",
                "Час очікування відповіді сервера вичерпано.");
        }
        catch (JsonException ex)
        {
            await ShowPageWarningAsync(
                "Не вдалося завантажити курс",
                $"Сервер повернув некоректні дані: {ex.Message}");
        }
        catch (Exception ex)
        {
            App.LogClientException($"HobbyDetailPage.LoadAsync ({_hobbyId})", ex);
            Debug.WriteLine($"Failed to load hobby details for {_hobbyId}: {ex}");
            await ShowPageWarningAsync(
                "Не вдалося завантажити курс",
                "Сталася неочікувана помилка під час завантаження курсу.");
        }
    }

    private async Task LoadHobbyDetailsCoreAsync()
    {
        var userId = _auth.CurrentUserId ?? Guid.Empty;
        var details = await _api.GetHobbyDetailsAsync(_hobbyId, userId);
        if (details?.Hobby is null)
        {
            await ShowPageWarningAsync(
                "Не вдалося завантажити курс",
                "Сервер не повернув дані курсу.");
            return;
        }
        _hobby = details.Hobby;
        _hobby.Tasks ??= new List<TaskEntity>();
        _hobby.Tasks = _hobby.Tasks.OrderBy(task => task.OrderIndex).ToList();
        var isWorkshop = _hobby.IsWorkshop;
        await LoadLocationsAsync();
        _isSubscribed = details.IsSubscribed;
        var canViewFullSteps = details.CanViewFullSteps || details.IsSubscribed ||
            (_auth.CurrentUserId is Guid currentUserId &&
             currentUserId != Guid.Empty && currentUserId == _hobby.AuthorId);
        foreach (var task in _hobby.Tasks)
        {
            task.CanViewDetails = canViewFullSteps;
            task.IsDetailsExpanded = false;
        }
        _totalTaskCount = details.TotalTaskCount;
        UpdateTaskProgress();
        _promoDiscount = 0;
        _appliedPromoCode = null;
        _basePrice = _hobby.EstimatedMonthlyCost;
        UpdatePrice();
        PromoEntryBlock.IsVisible = _basePrice > 0;
        PromoStatusLabel.IsVisible = false;
        PromoStatusLabel.Text = string.Empty;
        FreeCoursePromoLabel.Text = _hobby.IsWorkshop
            ? "Цей майстер-клас безкоштовний — промокод не потрібен"
            : "Цей курс безкоштовний — промокод не потрібен";
        FreeCoursePromoLabel.IsVisible = _basePrice <= 0;

        TitleLabel.Text = _hobby.Title;
        DescriptionLabel.Text = _hobby.Description;
        ActivityTypeLabel.Text = isWorkshop ? "МАЙСТЕР-КЛАС" : "КУРС";
        ActivityTypeBadge.BackgroundColor = Color.FromArgb(isWorkshop ? "#C86D51" : "#1B4332");
        CourseMetricsLabel.IsVisible = !isWorkshop;
        CourseMetricsLabel.Text = $"Кроків: {_hobby.Tasks.Count} · Нагорода: {_hobby.Tasks.Sum(task => task.XpReward)} XP";
        WorkshopDetailsPanel.IsVisible = isWorkshop;
        WorkshopDateLabel.Text = _hobby.StartDate.HasValue
            ? $"Дата й час: {_hobby.StartDate.Value.ToLocalTime():dd.MM.yyyy HH:mm}"
            : "Дату й час не вказано";
        WorkshopAddressLabel.Text = string.IsNullOrWhiteSpace(_hobby.LocationAddress)
            ? "Адресу не вказано"
            : $"Адреса: {_hobby.LocationAddress}";
        CraftMapButton.IsVisible = isWorkshop && _hobby.IsOffline &&
            !string.IsNullOrWhiteSpace(_hobby.LocationAddress);
        CategoryLabel.Text = _hobby.Category;
        DifficultyLabel.Text = _hobby.Difficulty;
        AuthorLabel.Text = $"Автор: {details.AuthorName ?? "Не вказано"}";
        RatingLabel.Text = $"Рейтинг: {details.AverageRating:0.0} ★";
        FavoriteLabel.Text = details.IsFavorite ? "В обраному" : "В обране";
        FavoriteHeartPath.Fill = details.IsFavorite
            ? Color.FromArgb("#1B4332")
            : Colors.Transparent;
        FavoriteHeartPath.Stroke = Color.FromArgb("#1B4332");
        FavoriteHeartPath.StrokeThickness = details.IsFavorite ? 1.5 : 1.8;
        CoverImage.Source = string.IsNullOrWhiteSpace(_hobby.CoverImageUrl)
            ? (_hobby.ImageUrl is null ? null : ImageSource.FromUri(new Uri(_hobby.ImageUrl)))
            : ImageSource.FromUri(new Uri(_hobby.CoverImageUrl));
        EditButton.IsVisible = _auth.CurrentUserId == _hobby.AuthorId;
        BindableLayout.SetItemsSource(StepsLayout, _hobby.Tasks);
        UpdateSubscribeButton();
        CourseStepsBlock.IsVisible = !isWorkshop;
        FinalReportBlock.IsVisible = !isWorkshop && details.IsCompleted && _isSubscribed;

        await RefreshCommentsAsync();
        ReviewCarousel.ItemsSource = _rootComments
            .Where(c => c.IsFinalReport && !string.IsNullOrWhiteSpace(c.MediaUrl))
            .ToList();
        AnimationHelper.AttachPressAnimations(PageContent);
    }

    private async Task LoadLocationsAsync()
    {
        _locations = await _api.GetHobbyLocationsAsync(_hobbyId);
        LocationsCard.IsVisible = _locations.Count > 0;
        BindableLayout.SetItemsSource(LocationsList, _locations);
        var showAuthorAddress = _hobby is { IsOffline: true } &&
            !string.IsNullOrWhiteSpace(_hobby.LocationAddress);
        AuthorLocationBadge.IsVisible = showAuthorAddress;
        AuthorLocationAddressLabel.Text = _hobby?.LocationAddress;

        _mapReady = false;
        _pendingLocationFocus = null;
        LocationsMapWebView.Source = new HtmlWebViewSource
        {
            Html = LeafletMapHtmlBuilder.Build(_locations.Select(location =>
                new LeafletMapPin(
                    location.Title,
                    location.Address,
                    location.ScheduleInfo,
                    location.Latitude,
                    location.Longitude,
                    location.IsPrimaryAuthorLocation)).ToList())
        };
    }

    private void OnLocationsMapNavigated(object? sender, WebNavigatedEventArgs e)
    {
        _mapReady = e.Result == WebNavigationResult.Success;
        if (_mapReady && _pendingLocationFocus is { } location)
        {
            _pendingLocationFocus = null;
            _ = FocusLocationAsync(location);
        }
    }

    private async void OnLocationTapped(object? sender, TappedEventArgs e)
    {
        if (sender is TapGestureRecognizer { CommandParameter: HobbyLocationDto location })
        {
            if (!_mapReady)
            {
                _pendingLocationFocus = location;
                return;
            }

            await FocusLocationAsync(location);
        }
    }

    private Task<string> FocusLocationAsync(HobbyLocationDto location)
    {
        var latitude = location.Latitude.ToString("R", CultureInfo.InvariantCulture);
        var longitude = location.Longitude.ToString("R", CultureInfo.InvariantCulture);
        return LocationsMapWebView.EvaluateJavaScriptAsync(
            $"focusLocation({latitude}, {longitude})");
    }

    private async Task RefreshCommentsAsync()
    {
        var comments = await _api.GetCommentsAsync(
            _hobbyId, _auth.CurrentUserId ?? Guid.Empty);
        _rootComments = comments.Where(comment => comment.ParentCommentId is null).ToList();

        foreach (var comment in _rootComments)
        {
            comment.IsAuthorReply = _hobby is not null && comment.UserId == _hobby.AuthorId;
            comment.Replies = comment.Replies
                .Concat(comments.Where(reply => reply.ParentCommentId == comment.Id))
                .GroupBy(reply => reply.Id)
                .Select(group => group.First())
                .OrderBy(reply => reply.CreatedAt)
                .ToList();

            foreach (var reply in comment.Replies)
                reply.IsAuthorReply = _hobby is not null && reply.UserId == _hobby.AuthorId;
        }

        CommentsCollectionView.ItemsSource = _rootComments;
    }

    private void UpdatePrice()
    {
        if (_hobby is null)
            return;
        var authorDiscount = Math.Clamp(_hobby.DiscountPercent, 0, 100);
        var firstDiscountPrice = _basePrice * (100 - authorDiscount) / 100m;
        var finalPrice = firstDiscountPrice * (100 - _promoDiscount) / 100m;
        OldPriceLabel.IsVisible = _basePrice > 0 && (authorDiscount > 0 || _promoDiscount > 0);
        OldPriceLabel.Text = $"{(_promoDiscount > 0 ? firstDiscountPrice : _basePrice):F0} грн";
        PriceLabel.Text = _promoDiscount > 0
            ? $"{finalPrice:F0} грн (-{_promoDiscount}%)"
            : finalPrice <= 0 ? "Безкоштовно" : $"{finalPrice:F0} грн";
        UpdateSubscribeButton(finalPrice);
    }

    private async void OnApplyPromoClicked(object? sender, EventArgs e)
    {
        if (_hobby is null || _hobby.EstimatedMonthlyCost <= 0)
        {
            PromoEntryBlock.IsVisible = false;
            FreeCoursePromoLabel.IsVisible = true;
            return;
        }

        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }
        var code = PromoCodeEntry.Text?.Trim();
        _appliedPromoCode = null;
        _promoDiscount = 0;
        UpdatePrice();
        PromoStatusLabel.IsVisible = false;
        if (string.IsNullOrWhiteSpace(code))
        {
            PromoStatusLabel.Text = "Введіть промокод.";
            PromoStatusLabel.IsVisible = true;
            return;
        }
        var (discount, error) = await _api.ValidatePromoCodeAsync(userId.Value, code, _hobbyId);
        if (error is not null)
        {
            PromoStatusLabel.Text = error;
            PromoStatusLabel.TextColor = Color.FromArgb("#C86D51");
            PromoStatusLabel.IsVisible = true;
            return;
        }

        _appliedPromoCode = code;
        _promoDiscount = discount;
        UpdatePrice();
        var priceBeforePromo = _basePrice * (100 - Math.Clamp(_hobby.DiscountPercent, 0, 100)) / 100m;
        var savedAmount = priceBeforePromo * discount / 100m;
        PromoStatusLabel.TextColor = Color.FromArgb("#1B4332");
        PromoStatusLabel.Text =
            $"✓ Промокод застосовано! Ваша знижка {discount}% (економія {savedAmount:F0} грн)";
        PromoStatusLabel.IsVisible = true;
    }

    private void UpdateSubscribeButton(decimal? finalPrice = null)
    {
        if (_hobby is null)
            return;

        var authorDiscount = Math.Clamp(_hobby.DiscountPercent, 0, 100);
        var discountedPrice = _basePrice * (100 - authorDiscount) / 100m;
        var currentPrice = discountedPrice * (100 - _promoDiscount) / 100m;
        if (_auth.CurrentUserId == _hobby.AuthorId)
            SubscribeButton.Text = _hobby.IsWorkshop ? "Ви є автором майстер-класу" : "Ви є автором курсу";
        else if (_isSubscribed)
            SubscribeButton.Text = _hobby.IsWorkshop
                ? "Ви записані на майстер-клас"
                : "Ви підписані на курс";
        else
        {
            var price = finalPrice ?? currentPrice;
            SubscribeButton.Text = price <= 0
                ? _hobby.IsWorkshop ? "Записатися на майстер-клас" : "Підписатися на курс"
                : _hobby.IsWorkshop
                    ? $"Записатися на майстер-клас за {price:F0} грн"
                    : $"Підписатися на курс за {price:F0} грн";
        }

        SubscribeButton.IsEnabled = _auth.CurrentUserId != _hobby.AuthorId && !_isSubscribed;
    }

    private async void OnCraftMapClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync("//CraftMapPage");
    }

    private async void OnSubscribeClicked(object? sender, EventArgs e)
    {
        try
        {
            await SubscribeToCourseAsync();
        }
        catch (HttpRequestException ex)
        {
            await ShowPageWarningAsync("Не вдалося підписатися", ex.Message);
        }
        catch (TaskCanceledException)
        {
            await ShowPageWarningAsync(
                "Не вдалося підписатися",
                "Час очікування відповіді сервера вичерпано.");
        }
        catch (JsonException ex)
        {
            await ShowPageWarningAsync(
                "Не вдалося підписатися",
                $"Сервер повернув некоректні дані: {ex.Message}");
        }
    }

    private async Task SubscribeToCourseAsync()
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        try
        {
            var (success, error) = await _api.SubscribeAsync(
                _hobbyId, userId.Value, _appliedPromoCode);
            if (!success)
            {
                await ShowPageWarningAsync(
                    "Не вдалося підписатися",
                    error ?? "Сервер відхилив запит на підписку.");
                return;
            }

            _isSubscribed = true;
            UpdateSubscribeButton();
            CourseStepsBlock.IsVisible = _hobby is not null && !_hobby.IsWorkshop;
            await LoadAsync();
        }
        catch (HttpRequestException ex)
        {
            await ShowPageWarningAsync("Не вдалося підписатися", ex.Message);
        }
        catch (TaskCanceledException)
        {
            await ShowPageWarningAsync(
                "Не вдалося підписатися",
                "Час очікування відповіді сервера вичерпано.");
        }
        catch (JsonException ex)
        {
            await ShowPageWarningAsync(
                "Не вдалося підписатися",
                $"Сервер повернув некоректні дані: {ex.Message}");
        }
    }

    private Task<bool> ShowPageWarningAsync(string title, string message) =>
        ActionModal.ShowAsync(
            title,
            message,
            "Зрозуміло",
            string.Empty,
            Color.FromArgb("#C86D51"));

    private void UpdateTaskProgress()
    {
        if (_hobby is null)
            return;

        var completedTasks = _hobby.Tasks.Where(task => task.IsCompleted).ToList();
        var completedCount = completedTasks.Count;
        var progress = _totalTaskCount == 0 ? 0 : (double)completedCount / _totalTaskCount;
        var earnedXp = completedTasks.Sum(task => task.XpReward > 0 ? task.XpReward : 50);

        ProgressLabel.Text = $"Прогрес: {(int)Math.Round(progress * 100)}%";
        EarnedXpLabel.Text = $"{earnedXp} XP";
        CourseProgressBar.Progress = progress;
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

        if (_replyToComment is not null)
        {
            var reply = await _api.ReplyToCommentAsync(_hobbyId, _replyToComment.Id, new ReplyCommentDto
            {
                UserId = userId.Value,
                AuthorName = _auth.CurrentFullName,
                Text = CommentEditor.Text.Trim()
            });
            if (reply is null)
            {
                await DisplayAlertAsync("Помилка", "Не вдалося надіслати відповідь.", "OK");
                return;
            }
            ResetReplyMode();
        }
        else
        {
            var comment = await _api.AddCommentAsync(_hobbyId, new HobbyCommentDto
            {
                UserId = userId.Value,
                AuthorName = _auth.CurrentFullName,
                Text = CommentEditor.Text.Trim(),
                IsQuestionToAuthor = QuestionCheckBox.IsChecked
            });
            if (comment is null)
            {
                await DisplayAlertAsync("Помилка", "Не вдалося надіслати коментар.", "OK");
                return;
            }
            QuestionCheckBox.IsChecked = false;
        }
        CommentEditor.Text = string.Empty;
        await RefreshCommentsAsync();
    }

    private async void OnEditClicked(object? sender, EventArgs e)
    {
        await Shell.Current.GoToAsync($"CourseEditorPage?hobbyId={_hobbyId}");
    }

    private async void OnFavoriteClicked(object? sender, TappedEventArgs e)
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

    private async void OnAuthorTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not TapGestureRecognizer { CommandParameter: Guid userId })
            return;
        if (userId == Guid.Empty)
        {
            await ShowPageWarningAsync("Профіль автора недоступний", "Не вдалося визначити автора.");
            return;
        }
        await Shell.Current.GoToAsync($"UserPublicProfilePage?userId={userId}");
    }

    private async void OnCourseAuthorTapped(object? sender, TappedEventArgs e)
    {
        if (_hobby is null)
            return;
        var authorId = _hobby.AuthorId;
        if (authorId == Guid.Empty)
        {
            await ShowPageWarningAsync("Профіль автора недоступний", "Не вдалося визначити автора.");
            return;
        }

        try
        {
            await Shell.Current.GoToAsync(
                nameof(UserPublicProfilePage),
                new Dictionary<string, object> { ["userId"] = authorId.ToString() });
        }
        catch (Exception ex)
        {
            App.LogClientException($"HobbyDetailPage.NavigateToAuthor ({authorId})", ex);
            Debug.WriteLine($"Failed to navigate to author profile {authorId}: {ex}");
            await ShowPageWarningAsync(
                "Профіль автора недоступний",
                "Не вдалося відкрити профіль автора. Спробуйте ще раз.");
        }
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
        var comment = await _api.AddCommentAsync(_hobbyId, new HobbyCommentDto
        {
            UserId = userId.Value,
            AuthorName = _auth.CurrentFullName,
            Text = FinalReportEditor.Text,
            MediaUrl = _finalMediaUrl,
            MediaType = _finalMediaType,
            IsFinalReport = true
        });
        if (comment is null)
        {
            await DisplayAlertAsync("Помилка", "Не вдалося опублікувати фінальний звіт.", "OK");
            return;
        }
        FinalReportEditor.Text = string.Empty;
        await RefreshCommentsAsync();
    }

    private void OnReviewTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Border border || border.BindingContext is not HobbyCommentEntity review)
            return;
        _ = AnimationHelper.AnimatePressAsync(border);
        ModalReviewImage.Source = string.IsNullOrWhiteSpace(review.MediaUrl)
            ? null
            : ImageSource.FromUri(new Uri(review.MediaUrl));
        ModalReviewAuthor.Text = review.AuthorName;
        ModalReviewDate.Text = review.CreatedAt.ToString("dd.MM.yyyy HH:mm");
        ModalReviewText.Text = review.Text;
        ReviewModal.IsVisible = true;
    }

    private void OnCloseReviewModal(object? sender, EventArgs e)
    {
        ReviewModal.IsVisible = false;
    }

    private void OnStepImageTapped(object? sender, TappedEventArgs e)
    {
        if (sender is not Image { BindingContext: TaskEntity task } ||
            !string.Equals(task.MediaType, "Image", StringComparison.OrdinalIgnoreCase) ||
            !Uri.TryCreate(task.MediaUrl, UriKind.Absolute, out var imageUri))
            return;

        StepImageViewer.Source = ImageSource.FromUri(imageUri);
        StepImageModal.IsVisible = true;
    }

    private void OnToggleStepDetailsClicked(object? sender, EventArgs e)
    {
        if (sender is Button { CommandParameter: TaskEntity task } &&
            task.CanViewDetails)
            task.IsDetailsExpanded = !task.IsDetailsExpanded;
    }

    private void OnCloseStepImageModal(object? sender, EventArgs e)
    {
        StepImageModal.IsVisible = false;
        StepImageViewer.Source = null;
    }

    private async void OnReplyCommentClicked(object? sender, EventArgs e)
    {
        if (sender is not Button button || button.CommandParameter is not HobbyCommentEntity comment)
            return;
        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            AppNavigator.ShowLogin();
            return;
        }

        _replyToComment = comment;
        ReplyTargetLabel.Text = $"Відповідь користувачу {comment.AuthorName}";
        ReplyTargetPanel.IsVisible = true;
        CancelReplyButton.IsVisible = true;
        QuestionOption.IsVisible = false;
        CommentSendButton.Text = "Надіслати відповідь";
        CommentEditor.Placeholder = "Напишіть відповідь...";
        CommentEditor.Focus();
    }

    private void OnCancelReplyClicked(object? sender, EventArgs e) => ResetReplyMode();

    private void ResetReplyMode()
    {
        _replyToComment = null;
        CommentEditor.Text = string.Empty;
        QuestionCheckBox.IsChecked = false;
        ReplyTargetPanel.IsVisible = false;
        CancelReplyButton.IsVisible = false;
        QuestionOption.IsVisible = true;
        CommentSendButton.Text = "Надіслати";
        CommentEditor.Placeholder = "Залишити відгук або поставити питання автору";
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
        await RefreshCommentsAsync();
    }

    private async void OnStepChecked(object? sender, CheckedChangedEventArgs e)
    {
        if (!e.Value || sender is not CheckBox checkBox ||
            checkBox.BindingContext is not TaskEntity task || task.IsCompleted)
            return;

        if (!_isSubscribed)
        {
            task.IsCompleted = false;
            checkBox.IsChecked = false;
            if (await ActionModal.ShowAsync(
                    "Потрібна підписка на курс",
                    "Підпишіться на курс, щоб виконувати завдання та отримувати XP.",
                    "Підписатися зараз",
                    "Пізніше",
                    Color.FromArgb("#1B4332"),
                    Color.FromArgb("#C86D51")))
                await SubscribeToCourseAsync();
            return;
        }

        var userId = _auth.CurrentUserId;
        if (userId is null)
        {
            checkBox.IsChecked = false;
            AppNavigator.ShowLogin();
            return;
        }

        if (!_pendingTaskIds.Add(task.Id))
            return;

        checkBox.IsEnabled = false;
        task.IsCompleted = true;
        UpdateTaskProgress();
        var completed = false;
        var failureMessage = "Бали за це завдання вже отримано або підписка відсутня.";
        try
        {
            completed = await _api.CompleteTaskAsync(task.Id, userId.Value);
        }
        catch (HttpRequestException ex)
        {
            failureMessage = $"Не вдалося зв'язатися з сервером: {ex.Message}";
        }
        catch (TaskCanceledException)
        {
            failureMessage = "Час очікування відповіді сервера вичерпано.";
        }
        finally
        {
            _pendingTaskIds.Remove(task.Id);
            checkBox.IsEnabled = true;
        }

        if (completed)
            return;

        task.IsCompleted = false;
        UpdateTaskProgress();
        await ActionModal.ShowAsync(
            "Не вдалося виконати завдання",
            $"{failureMessage} Стан завдання відновлено.",
            "Зрозуміло",
            string.Empty,
            Color.FromArgb("#C86D51"));
    }
}
