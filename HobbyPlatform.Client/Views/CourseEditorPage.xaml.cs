using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Dtos.Hobbies;
using HobbyPlatform.Shared.Entities;
using System.Collections.ObjectModel;
using System.Globalization;

namespace HobbyPlatform.Client.Views;

[QueryProperty(nameof(HobbyId), "hobbyId")]
public partial class CourseEditorPage : ContentPage
{
    private readonly AuthService _auth;
    private readonly HobbyApiService _api;
    private Guid _hobbyId;
    private bool _isEditing;
    private bool _isLoading;
    private bool _isApplyingAddressSuggestion;
    private int? _editingStepIndex;
    private string? _coverUrl;
    private string? _stepMediaUrl;
    private string? _stepMediaType;
    private double? _latitude;
    private double? _longitude;
    private CancellationTokenSource? _addressSearchCancellation;
    private readonly List<HobbyTaskDto> _steps = [];
    private readonly ObservableCollection<AddressSuggestionDto> _addressSuggestions = [];

    public string HobbyId
    {
        set
        {
            if (Guid.TryParse(value, out _hobbyId))
            {
                _isEditing = true;
                _ = LoadAsync();
            }
        }
    }

    public CourseEditorPage()
    {
        InitializeComponent();
        _auth = ServiceHelper.Get<AuthService>();
        _api = ServiceHelper.Get<HobbyApiService>();
        StepsCollectionView.ItemsSource = _steps;
        AddressSuggestionsView.ItemsSource = _addressSuggestions;
        UpdateActivityTypeForm();
        UpdateXpLimitIndicator();
    }

    private async Task LoadAsync()
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;
        _isLoading = true;
        try
        {
            var details = await _api.GetHobbyDetailsAsync(_hobbyId, userId.Value);
            var hobby = details?.Hobby;
            if (hobby is null)
                return;
            if (hobby.AuthorId != userId.Value)
                return;

            PageTitleLabel.Text = "Редагувати активність";
            Title = hobby.IsWorkshop ? "Редагування майстер-класу" : "Редагування курсу";
            TitleEntry.Text = hobby.Title;
            DescriptionEditor.Text = hobby.Description;
            CategoryPicker.SelectedItem = hobby.Category;
            DifficultyPicker.SelectedItem = GetDifficultyLabel(hobby.Difficulty);
            FormatPicker.SelectedItem = GetFormatLabel(hobby.Format);
            IsOfflineSwitch.IsToggled = hobby.IsOffline;
            _latitude = hobby.Latitude;
            _longitude = hobby.Longitude;
            LocationAddressEntry.Text = hobby.LocationAddress;
            LocationAddressPanel.IsVisible = hobby.IsOffline;
            LocationAddressPanel.Opacity = hobby.IsOffline ? 1 : 0;
            LocationAddressPanel.TranslationY = 0;
            CostEntry.Text = hobby.EstimatedMonthlyCost.ToString("0.##", CultureInfo.InvariantCulture);
            DiscountEntry.Text = hobby.DiscountPercent.ToString();
            TypePicker.SelectedItem = hobby.IsWorkshop ? "Майстер-клас" : "Курс";
            if (hobby.StartDate.HasValue)
            {
                StartModePicker.SelectedIndex = 1;
                StartDatePicker.Date = hobby.StartDate.Value.ToLocalTime().Date;
                StartTimePicker.Time = hobby.StartDate.Value.ToLocalTime().TimeOfDay;
            }
            else
            {
                StartModePicker.SelectedIndex = 0;
            }
            _coverUrl = hobby.CoverImageUrl ?? hobby.ImageUrl;
            CoverPreview.Source = CreateImageSource(_coverUrl);
            _steps.Clear();
            foreach (var task in hobby.Tasks)
                _steps.Add(new HobbyTaskDto
                {
                    Id = task.Id,
                    Title = task.Title,
                    Description = task.Description,
                    DetailedInstructions = task.DetailedInstructions,
                    MediaUrl = task.MediaUrl,
                    MediaType = task.MediaType,
                    OrderIndex = task.OrderIndex,
                    XpReward = task.XpReward
                });
            StepsCollectionView.ItemsSource = null;
            StepsCollectionView.ItemsSource = _steps;
        }
        finally
        {
            _isLoading = false;
            UpdateActivityTypeForm();
            UpdateXpLimitIndicator();
        }
    }

    private void OnActivityTypeChanged(object? sender, EventArgs e)
    {
        if (!_isLoading && CourseStepsEditor is not null)
            UpdateActivityTypeForm();
    }

    private void UpdateActivityTypeForm()
    {
        var isWorkshop = TypePicker.SelectedItem?.ToString() == "Майстер-клас";
        CourseStepsEditor.IsVisible = !isWorkshop;
        StartModePicker.IsVisible = !isWorkshop;
        StartDateGrid.IsVisible = isWorkshop || StartModePicker.SelectedIndex == 1;
        StartDateHeading.Text = isWorkshop
            ? "Дата й час проведення майстер-класу"
            : "Старт курсу";
        StartModeHeading.IsVisible = !isWorkshop;
        DescriptionEditor.Placeholder = isWorkshop
            ? "Опис або програма / план зустрічі"
            : "Опис курсу";
        SaveButton.Text = isWorkshop ? "Зберегти майстер-клас" : "Зберегти курс";
        AddStepButton.Text = _editingStepIndex.HasValue
            ? "Зберегти зміни кроку"
            : "Додати крок";
        UpdateXpLimitIndicator();
    }

    private async void OnOfflineToggled(object? sender, ToggledEventArgs e)
    {
        if (_isLoading)
            return;

        if (e.Value)
        {
            LocationAddressPanel.IsVisible = true;
            LocationAddressPanel.Opacity = 0;
            LocationAddressPanel.TranslationY = -8;
            await Task.WhenAll(
                LocationAddressPanel.FadeToAsync(1, 220),
                LocationAddressPanel.TranslateToAsync(0, 0, 220, Easing.CubicOut));
        }
        else
        {
            CancelAddressSearch();
            AddressSuggestionsPanel.IsVisible = false;
            await LocationAddressPanel.FadeToAsync(0, 160);
            LocationAddressPanel.IsVisible = false;
            LocationAddressPanel.TranslationY = 0;
        }
    }

    private async void OnLocationAddressChanged(object? sender, TextChangedEventArgs e)
    {
        if (_isLoading || _isApplyingAddressSuggestion)
            return;

        _latitude = null;
        _longitude = null;
        var query = e.NewTextValue?.Trim() ?? string.Empty;
        CancelAddressSearch();
        _addressSuggestions.Clear();
        AddressSuggestionsStatusLabel.IsVisible = false;
        AddressSuggestionsView.HeightRequest = 0;
        AddressSuggestionsPanel.IsVisible = false;

        if (query.Length < 3 || !IsOfflineSwitch.IsToggled)
        {
            return;
        }

        var cancellation = new CancellationTokenSource();
        _addressSearchCancellation = cancellation;
        await LoadAddressSuggestionsAsync(query, cancellation);
    }

    private async Task LoadAddressSuggestionsAsync(
        string query,
        CancellationTokenSource cancellation)
    {
        try
        {
            await Task.Delay(400, cancellation.Token);
            var suggestions = await _api.SearchAddressSuggestionsAsync(query, cancellation.Token);
            if (cancellation.IsCancellationRequested ||
                !string.Equals(LocationAddressEntry.Text?.Trim(), query, StringComparison.Ordinal) ||
                !IsOfflineSwitch.IsToggled)
                return;

            foreach (var suggestion in suggestions)
                _addressSuggestions.Add(suggestion);
            AddressSuggestionsView.HeightRequest = Math.Min(210, _addressSuggestions.Count * 42);
            AddressSuggestionsPanel.IsVisible = _addressSuggestions.Count > 0;
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
        }
        catch (OperationCanceledException)
        {
            ShowAddressSuggestionError(query);
        }
        catch (HttpRequestException)
        {
            ShowAddressSuggestionError(query);
        }
        catch (System.Text.Json.JsonException)
        {
            ShowAddressSuggestionError(query);
        }
        finally
        {
            if (ReferenceEquals(_addressSearchCancellation, cancellation))
                _addressSearchCancellation = null;
            cancellation.Dispose();
        }
    }

    private void ShowAddressSuggestionError(string query)
    {
        if (!string.Equals(LocationAddressEntry.Text?.Trim(), query, StringComparison.Ordinal) ||
            !IsOfflineSwitch.IsToggled)
            return;

        AddressSuggestionsStatusLabel.Text = "Не вдалося завантажити підказки адреси.";
        AddressSuggestionsStatusLabel.IsVisible = true;
        AddressSuggestionsView.HeightRequest = 0;
        AddressSuggestionsPanel.IsVisible = true;
    }

    private void OnAddressSuggestionSelected(object? sender, SelectionChangedEventArgs e)
    {
        if (e.CurrentSelection.FirstOrDefault() is not AddressSuggestionDto suggestion)
            return;

        CancelAddressSearch();
        _isApplyingAddressSuggestion = true;
        LocationAddressEntry.Text = suggestion.Address;
        _isApplyingAddressSuggestion = false;
        _latitude = suggestion.Latitude;
        _longitude = suggestion.Longitude;
        _addressSuggestions.Clear();
        AddressSuggestionsView.HeightRequest = 0;
        AddressSuggestionsPanel.IsVisible = false;
        AddressSuggestionsView.SelectedItem = null;
    }

    private void CancelAddressSearch()
    {
        _addressSearchCancellation?.Cancel();
        _addressSearchCancellation = null;
    }

    private void OnStartModeChanged(object? sender, EventArgs e)
    {
        if (TypePicker.SelectedItem?.ToString() != "Майстер-клас")
            StartDateGrid.IsVisible = StartModePicker.SelectedIndex == 1;
    }

    private async void OnCoverClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Оберіть обкладинку",
            FileTypes = FilePickerFileType.Images
        });
        if (file is null)
            return;
        var media = await _api.UploadMediaAsync(userId.Value, file, "Course cover");
        if (media is null)
            return;
        _coverUrl = media.Url;
        CoverPreview.Source = CreateImageSource(media.Url);
    }

    private async void OnStepImageClicked(object? sender, EventArgs e) =>
        await PickStepMediaAsync(false);

    private async void OnStepVideoClicked(object? sender, EventArgs e) =>
        await PickStepMediaAsync(true);

    private async Task PickStepMediaAsync(bool video)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;
        var file = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = video ? "Оберіть відео кроку" : "Оберіть фото кроку",
            FileTypes = video ? FilePickerFileType.Videos : FilePickerFileType.Images
        });
        if (file is null)
            return;
        var media = await _api.UploadMediaAsync(userId.Value, file, StepTitleEntry.Text);
        if (media is null)
            return;
        _stepMediaUrl = media.Url;
        _stepMediaType = video ? "Video" : "Image";
        StepMediaPreview.Source = video ? null : CreateImageSource(media.Url);
        StepMediaPreview.IsVisible = !video;
    }

    private void OnAddStepClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(StepTitleEntry.Text))
            return;
        var step = new HobbyTaskDto
        {
            Title = StepTitleEntry.Text.Trim(),
            Description = StepDescriptionEditor.Text?.Trim() ?? string.Empty,
            DetailedInstructions = StepInstructionsEditor.Text?.Trim(),
            MediaUrl = _stepMediaUrl,
            MediaType = _stepMediaType,
            OrderIndex = (_editingStepIndex ?? _steps.Count) + 1,
            XpReward = 50
        };
        if (_editingStepIndex is int index)
        {
            step.Id = _steps[index].Id;
            step.XpReward = _steps[index].XpReward;
            _steps[index] = step;
        }
        else
        {
            _steps.Add(step);
        }
        StepsCollectionView.ItemsSource = null;
        StepsCollectionView.ItemsSource = _steps;
        UpdateXpLimitIndicator();
        ClearStepForm();
    }

    private void OnEditStepClicked(object? sender, EventArgs e)
    {
        if (sender is not Button { CommandParameter: HobbyTaskDto step })
            return;

        var index = _steps.IndexOf(step);
        if (index < 0)
            return;

        _editingStepIndex = index;
        StepTitleEntry.Text = step.Title;
        StepDescriptionEditor.Text = step.Description;
        StepInstructionsEditor.Text = step.DetailedInstructions;
        _stepMediaUrl = step.MediaUrl;
        _stepMediaType = step.MediaType;
        StepMediaPreview.Source = step.MediaType == "Image"
            ? CreateImageSource(step.MediaUrl)
            : null;
        StepMediaPreview.IsVisible = StepMediaPreview.Source is not null;
        AddStepButton.Text = "Зберегти зміни кроку";
    }

    private void ClearStepForm()
    {
        StepTitleEntry.Text = string.Empty;
        StepDescriptionEditor.Text = string.Empty;
        StepInstructionsEditor.Text = string.Empty;
        _stepMediaUrl = null;
        _stepMediaType = null;
        _editingStepIndex = null;
        StepMediaPreview.Source = null;
        StepMediaPreview.IsVisible = false;
        AddStepButton.Text = "Додати крок";
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        var isWorkshop = TypePicker.SelectedItem?.ToString() == "Майстер-клас";
        var xpValidationMessage = isWorkshop ? null : GetXpValidationMessage();
        if (xpValidationMessage is not null)
        {
            await EditorModal.ShowAsync(
                "Перевірте бали за курс",
                xpValidationMessage,
                "Зрозуміло",
                string.Empty,
                Color.FromArgb("#C86D51"));
            return;
        }

        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;
        if (string.IsNullOrWhiteSpace(TitleEntry.Text))
            return;

        if (isWorkshop && IsOfflineSwitch.IsToggled &&
            string.IsNullOrWhiteSpace(LocationAddressEntry.Text))
        {
            await EditorModal.ShowAsync(
                "Потрібна адреса",
                "Для офлайн-майстер-класу вкажіть адресу проведення.",
                "Зрозуміло",
                string.Empty,
                Color.FromArgb("#C86D51"));
            return;
        }

        var costText = CostEntry.Text?.Trim().Replace(',', '.');
        decimal.TryParse(costText, NumberStyles.Number, CultureInfo.InvariantCulture, out var cost);
        int.TryParse(DiscountEntry.Text, out var discount);
        discount = Math.Clamp(discount, 0, 90);
        DateTime? startDate = null;
        if (isWorkshop || StartModePicker.SelectedIndex == 1)
        {
            var selectedDate = StartDatePicker.Date.GetValueOrDefault(DateTime.Today);
            var selectedTime = StartTimePicker.Time.GetValueOrDefault(TimeSpan.Zero);
            startDate = DateTime.SpecifyKind(
                new DateTime(selectedDate.Year, selectedDate.Month, selectedDate.Day,
                    selectedTime.Hours, selectedTime.Minutes, selectedTime.Seconds),
                DateTimeKind.Local).ToUniversalTime();
        }
        var dto = new CreateOrUpdateHobbyDto
        {
            AuthorId = userId.Value,
            Title = TitleEntry.Text,
            Description = DescriptionEditor.Text ?? string.Empty,
            Category = CategoryPicker.SelectedItem?.ToString() ?? "Малювання та живопис",
            Difficulty = DifficultyPicker.SelectedItem?.ToString() ?? "Початковий",
            Format = FormatPicker.SelectedItem?.ToString() ?? "Онлайн",
            EstimatedMonthlyCost = cost,
            CoverImageUrl = _coverUrl,
            IsCourse = !isWorkshop,
            IsWorkshop = isWorkshop,
            IsOffline = IsOfflineSwitch.IsToggled,
            LocationAddress = IsOfflineSwitch.IsToggled
                ? LocationAddressEntry.Text?.Trim()
                : null,
            Latitude = IsOfflineSwitch.IsToggled ? _latitude : null,
            Longitude = IsOfflineSwitch.IsToggled ? _longitude : null,
            StartDate = startDate,
            DiscountPercent = discount,
            Tasks = isWorkshop ? [] : _steps.Select((task, index) => new HobbyTaskDto
            {
                Id = task.Id,
                Title = task.Title,
                Description = task.Description,
                DetailedInstructions = task.DetailedInstructions,
                MediaUrl = task.MediaUrl,
                MediaType = task.MediaType,
                OrderIndex = index + 1,
                XpReward = task.XpReward
            }).ToList()
        };

        SaveButton.IsEnabled = false;
        try
        {
            var result = _isEditing
                ? await _api.UpdateHobbyAsync(_hobbyId, dto)
                : await _api.CreateHobbyAsync(dto);
            if (result.Hobby is not null)
                await Shell.Current.GoToAsync("..");
            else if (!string.IsNullOrWhiteSpace(result.Error))
                await EditorModal.ShowAsync(
                    "Не вдалося зберегти курс",
                    result.Error,
                    "Зрозуміло",
                    string.Empty,
                    Color.FromArgb("#C86D51"));
        }
        finally
        {
            SaveButton.IsEnabled = true;
        }
    }

    private void OnTaskXpChanged(object? sender, TextChangedEventArgs e)
    {
        if (sender is Entry { BindingContext: HobbyTaskDto task })
            task.XpReward = int.TryParse(e.NewTextValue, out var xp) ? xp : 0;
        UpdateXpLimitIndicator();
    }

    private void UpdateXpLimitIndicator()
    {
        var totalXp = _steps.Sum(step => (long)step.XpReward);
        XpLimitLabel.Text = $"Бали за курс: {totalXp} / 100 XP (макс. 50 XP за один крок)";
        XpLimitLabel.TextColor = GetXpValidationMessage() is null
            ? Color.FromArgb("#1B4332")
            : Color.FromArgb("#C86D51");
    }

    private string? GetXpValidationMessage()
    {
        var errors = new List<string>();
        if (_steps.Any(step => step.XpReward is < 5 or > 50))
            errors.Add("Для кожного кроку задайте від 5 до 50 XP.");
        if (_steps.Sum(step => (long)step.XpReward) > 100)
            errors.Add("Загальна кількість балів за курс не може перевищувати 100 XP.");
        return errors.Count == 0 ? null : string.Join(Environment.NewLine, errors);
    }

    private static string GetDifficultyLabel(string? difficulty) =>
        difficulty?.ToLowerInvariant() switch
        {
            "beginner" or "початковий" => "Початковий",
            "intermediate" or "середній" => "Середній",
            "advanced" or "просунутий" => "Просунутий",
            _ => "Початковий"
        };

    private static string GetFormatLabel(string? format) =>
        format?.ToLowerInvariant() switch
        {
            "online" or "онлайн" => "Онлайн",
            "offline" or "офлайн" => "Офлайн",
            "individual" or "індивідуально" => "Індивідуально",
            "group" or "у групі" => "У групі",
            _ => "Онлайн"
        };

    private static ImageSource? CreateImageSource(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
            return null;

        if (Uri.TryCreate(imageUrl, UriKind.Absolute, out var absoluteUri) &&
            (absoluteUri.Scheme == Uri.UriSchemeHttp ||
             absoluteUri.Scheme == Uri.UriSchemeHttps))
            return ImageSource.FromUri(absoluteUri);

        if (Uri.TryCreate($"http://localhost:5210/{imageUrl.TrimStart('/')}",
                UriKind.Absolute, out var localUri))
            return ImageSource.FromUri(localUri);

        return null;
    }
}
