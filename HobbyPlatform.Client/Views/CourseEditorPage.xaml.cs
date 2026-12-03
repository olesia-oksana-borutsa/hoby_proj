using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Dtos.Hobbies;
using HobbyPlatform.Shared.Entities;
using System.Collections.ObjectModel;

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
    private bool _loadedIsCourse;
    private bool _loadedIsWorkshop;
    private string? _loadedTypeSelection;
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
        UpdateXpLimitIndicator();
    }

    private async Task LoadAsync()
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;
        var details = await _api.GetHobbyDetailsAsync(_hobbyId, userId.Value);
        if (details is null)
            return;
        var hobby = details.Hobby;
        if (hobby.AuthorId != userId.Value)
            return;

        _isLoading = true;
        TitleEntry.Text = hobby.Title;
        DescriptionEditor.Text = hobby.Description;
        CategoryPicker.SelectedItem = hobby.Category;
        DifficultyPicker.SelectedItem = hobby.Difficulty;
        FormatPicker.SelectedItem = hobby.Format;
        IsOfflineSwitch.IsToggled = hobby.IsOffline;
        _latitude = hobby.Latitude;
        _longitude = hobby.Longitude;
        LocationAddressEntry.Text = hobby.LocationAddress;
        LocationAddressPanel.IsVisible = hobby.IsOffline;
        LocationAddressPanel.Opacity = hobby.IsOffline ? 1 : 0;
        LocationAddressPanel.TranslationY = 0;
        CostEntry.Text = hobby.EstimatedMonthlyCost.ToString();
        DiscountEntry.Text = hobby.DiscountPercent.ToString();
        TypePicker.SelectedItem = hobby.IsWorkshop ? "Майстер-клас" : "Курс";
        _loadedIsCourse = hobby.IsCourse;
        _loadedIsWorkshop = hobby.IsWorkshop;
        _loadedTypeSelection = TypePicker.SelectedItem?.ToString();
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
        CoverPreview.Source = _coverUrl is null ? null : ImageSource.FromUri(new Uri(_coverUrl));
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
        _isLoading = false;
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
        CoverPreview.Source = ImageSource.FromUri(new Uri(media.Url));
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
    }

    private void OnAddStepClicked(object? sender, EventArgs e)
    {
        if (string.IsNullOrWhiteSpace(StepTitleEntry.Text))
            return;
        _steps.Add(new HobbyTaskDto
        {
            Title = StepTitleEntry.Text.Trim(),
            Description = StepDescriptionEditor.Text?.Trim() ?? string.Empty,
            DetailedInstructions = StepInstructionsEditor.Text?.Trim(),
            MediaUrl = _stepMediaUrl,
            MediaType = _stepMediaType,
            OrderIndex = _steps.Count + 1,
            XpReward = 50
        });
        StepsCollectionView.ItemsSource = null;
        StepsCollectionView.ItemsSource = _steps;
        UpdateXpLimitIndicator();
        StepTitleEntry.Text = string.Empty;
        StepDescriptionEditor.Text = string.Empty;
        StepInstructionsEditor.Text = string.Empty;
        _stepMediaUrl = null;
        _stepMediaType = null;
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        var xpValidationMessage = GetXpValidationMessage();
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

        decimal.TryParse(CostEntry.Text, out var cost);
        int.TryParse(DiscountEntry.Text, out var discount);
        discount = Math.Clamp(discount, 0, 90);
        var selectedType = TypePicker.SelectedItem?.ToString();
        var preserveLoadedType = _isEditing && selectedType == _loadedTypeSelection;
        DateTime? startDate = null;
        if (StartModePicker.SelectedIndex == 1)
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
            IsCourse = preserveLoadedType
                ? _loadedIsCourse
                : selectedType != "Майстер-клас",
            IsWorkshop = preserveLoadedType
                ? _loadedIsWorkshop
                : selectedType == "Майстер-клас",
            IsOffline = IsOfflineSwitch.IsToggled,
            LocationAddress = IsOfflineSwitch.IsToggled
                ? LocationAddressEntry.Text?.Trim()
                : null,
            Latitude = IsOfflineSwitch.IsToggled ? _latitude : null,
            Longitude = IsOfflineSwitch.IsToggled ? _longitude : null,
            StartDate = startDate,
            DiscountPercent = discount,
            Tasks = _steps.Select((task, index) => new HobbyTaskDto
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
}
