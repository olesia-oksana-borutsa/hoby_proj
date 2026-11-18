using System.Net.Http.Json;
using HobbyPlatform.Shared.Dtos.Auth;
using Microsoft.Maui.Storage;

namespace HobbyPlatform.Client.Services;

public class AuthService
{
    public const string UserIdPreferenceKey = "session_user_id";
    private const string EmailKey = "session_email";
    private const string NameKey = "session_full_name";
    private const string OnboardingKey = "session_has_onboarding";

    private readonly HttpClient _http;

    public AuthService(HttpClient http)
    {
        _http = http;
    }

    public bool IsLoggedIn => CurrentUserId is not null;

    public Guid? CurrentUserId
    {
        get
        {
            var raw = Preferences.Default.Get(UserIdPreferenceKey, string.Empty);
            return Guid.TryParse(raw, out var userId) ? userId : null;
        }
    }

    public string CurrentEmail => Preferences.Default.Get(EmailKey, string.Empty);

    public string CurrentFullName => Preferences.Default.Get(NameKey, string.Empty);

    public bool HasCompletedOnboarding => Preferences.Default.Get(OnboardingKey, false);

    public async Task<AuthResult> LoginAsync(string email, string password)
    {
        return await SendAsync("api/Auth/login", new LoginDto
        {
            Email = email.Trim(),
            Password = password
        });
    }

    public async Task<AuthResult> RegisterAsync(string fullName, string email, string password)
    {
        return await SendAsync("api/Auth/register", new RegisterDto
        {
            FullName = fullName.Trim(),
            Email = email.Trim(),
            Password = password
        });
    }

    public void MarkOnboardingCompleted() =>
        Preferences.Default.Set(OnboardingKey, true);

    public void UpdateCachedName(string fullName) =>
        Preferences.Default.Set(NameKey, fullName.Trim());

    public void Logout()
    {
        Preferences.Default.Remove(UserIdPreferenceKey);
        Preferences.Default.Remove(EmailKey);
        Preferences.Default.Remove(NameKey);
        Preferences.Default.Remove(OnboardingKey);
    }

    private async Task<AuthResult> SendAsync<TRequest>(string url, TRequest body)
    {
        try
        {
            var response = await _http.PostAsJsonAsync(url, body, ApiHttp.Options);
            if (!response.IsSuccessStatusCode)
            {
                return AuthResult.Fail(await ApiHttp.ReadErrorAsync(response));
            }

            var session = await response.Content.ReadFromJsonAsync<AuthResponseDto>(ApiHttp.Options);
            if (session is null || session.UserId == Guid.Empty)
            {
                return AuthResult.Fail("Сервер не повернув ідентифікатор користувача.");
            }

            SaveSession(session);
            return AuthResult.Ok(session);
        }
        catch
        {
            return AuthResult.Fail("Немає з'єднання з API. Запустіть сервер на http://localhost:5210.");
        }
    }

    private static void SaveSession(AuthResponseDto session)
    {
        Preferences.Default.Set(UserIdPreferenceKey, session.UserId.ToString());
        Preferences.Default.Set(EmailKey, session.Email);
        Preferences.Default.Set(NameKey, session.FullName);
        Preferences.Default.Set(OnboardingKey, session.HasCompletedOnboarding);
    }
}

public sealed class AuthResult
{
    public bool Success { get; init; }
    public string? Error { get; init; }
    public AuthResponseDto? Session { get; init; }

    public static AuthResult Ok(AuthResponseDto session) => new()
    {
        Success = true,
        Session = session
    };

    public static AuthResult Fail(string error) => new()
    {
        Success = false,
        Error = error
    };
}
