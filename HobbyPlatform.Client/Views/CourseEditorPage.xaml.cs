using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Dtos.Hobbies;
using HobbyPlatform.Shared.Entities;

namespace HobbyPlatform.Client.Views;

[QueryProperty(nameof(HobbyId), "hobbyId")]
public partial class CourseEditorPage : ContentPage
{
    private readonly AuthService _auth;
    private readonly HobbyApiService _api;
    private Guid _hobbyId;
    private bool _isEditing;
    private string? _coverUrl;
    private string? _stepMediaUrl;
    private string? _stepMediaType;
    private readonly List<HobbyTaskDto> _steps = [];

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

        TitleEntry.Text = hobby.Title;
        DescriptionEditor.Text = hobby.Description;
        CategoryPicker.SelectedItem = hobby.Category;
        DifficultyPicker.SelectedItem = hobby.Difficulty;
        FormatPicker.SelectedItem = hobby.Format;
        CostEntry.Text = hobby.EstimatedMonthlyCost.ToString();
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
        StepTitleEntry.Text = string.Empty;
        StepDescriptionEditor.Text = string.Empty;
        StepInstructionsEditor.Text = string.Empty;
        _stepMediaUrl = null;
        _stepMediaType = null;
    }

    private async void OnSaveClicked(object? sender, EventArgs e)
    {
        var userId = _auth.CurrentUserId;
        if (userId is null)
            return;
        if (string.IsNullOrWhiteSpace(TitleEntry.Text))
            return;

        decimal.TryParse(CostEntry.Text, out var cost);
        int.TryParse(DiscountEntry.Text, out var discount);
        discount = Math.Clamp(discount, 0, 90);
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
            IsCourse = true,
            IsWorkshop = TypePicker.SelectedItem?.ToString() == "Майстер-клас",
            StartDate = startDate,
            DiscountPercent = discount,
            Tasks = _steps
        };

        SaveButton.IsEnabled = false;
        var result = _isEditing
            ? await _api.UpdateHobbyAsync(_hobbyId, dto)
            : await _api.CreateHobbyAsync(dto);
        SaveButton.IsEnabled = true;
        if (result.Hobby is not null)
            await Shell.Current.GoToAsync("..");
    }
}
