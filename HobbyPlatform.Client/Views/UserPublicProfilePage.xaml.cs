using HobbyPlatform.Client.Services;
using HobbyPlatform.Shared.Dtos.User;

namespace HobbyPlatform.Client.Views;

[QueryProperty(nameof(UserId), "userId")]
public partial class UserPublicProfilePage : ContentPage
{
    private readonly HobbyApiService _api;
    private Guid _userId;

    public string UserId
    {
        set
        {
            if (Guid.TryParse(value, out var userId))
            {
                _userId = userId;
                _ = LoadAsync();
            }
        }
    }

    public UserPublicProfilePage()
    {
        InitializeComponent();
        _api = ServiceHelper.Get<HobbyApiService>();
    }

    private async Task LoadAsync()
    {
        var profile = await _api.GetPublicProfileAsync(_userId);
        if (profile is null)
        {
            await DisplayAlertAsync("Профіль недоступний", "Не вдалося завантажити публічний профіль.", "OK");
            return;
        }

        BindingContext = profile;
        FullNameLabel.Text = profile.FullName;
        InitialsLabel.Text = GetInitials(profile.FullName);
        AvatarImage.Source = profile.AvatarUrl;
        BioLabel.Text = string.IsNullOrWhiteSpace(profile.Bio)
            ? "Користувач ще не додав опис."
            : profile.Bio;
        LevelLabel.Text = $"Рівень {Math.Max(profile.Level, 1)}";
        XpProgress.Progress = Math.Clamp(profile.TotalXp % 100, 0, 100) / 100d;
        XpLabel.Text = $"{profile.TotalXp} XP";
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
