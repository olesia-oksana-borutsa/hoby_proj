using System.Net.Http.Json;
using System.Net.Http.Headers;
using HobbyPlatform.Shared.Dtos.Auth;
using Microsoft.Maui.Storage;

namespace HobbyPlatform.Client.Services;

public class AuthService
{
    public const string UserIdPreferenceKey = "session_user_id";
    private const string EmailKey = "session_email";
    private const string NameKey = "session_full_name";
    private const string OnboardingKey = "session_has_onboarding";
    private const string AccessTokenKey = "hobbyspace_access_token";
    private const string ExpiresAtKey = "session_expires_at";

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

    public async Task LogoutAsync()
    {
        var userId = CurrentUserId;
        var accessToken = await SecureStorage.Default.GetAsync(AccessTokenKey);

        if (userId is not null)
        {
            try
            {
                using var request = new HttpRequestMessage(
                    HttpMethod.Post,
                    $"api/Auth/logout?userId={userId}");
                if (!string.IsNullOrWhiteSpace(accessToken))
                    request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
                await _http.SendAsync(request);
            }
            catch
            {
                // Local cleanup must still complete if the API is unavailable.
            }
        }

        SecureStorage.Default.Remove(AccessTokenKey);
        Preferences.Default.Remove(UserIdPreferenceKey);
        Preferences.Default.Remove(EmailKey);
        Preferences.Default.Remove(NameKey);
        Preferences.Default.Remove(OnboardingKey);
        Preferences.Default.Remove(ExpiresAtKey);
    }

    public async Task<bool> ValidateSessionAsync()
    {
        var userId = CurrentUserId;
        if (userId is null)
            return false;

        var accessToken = await SecureStorage.Default.GetAsync(AccessTokenKey);
        var expiresAtText = Preferences.Default.Get(ExpiresAtKey, string.Empty);
        if (string.IsNullOrWhiteSpace(accessToken) ||
            !DateTime.TryParse(
                expiresAtText,
                null,
                System.Globalization.DateTimeStyles.RoundtripKind,
                out var expiresAt) ||
            expiresAt <= DateTime.UtcNow)
        {
            await LogoutAsync();
            return false;
        }

        try
        {
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"api/Auth/session?userId={userId}");
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            using var response = await _http.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                await LogoutAsync();
                return false;
            }

            return true;
        }
        catch
        {
            await LogoutAsync();
            return false;
        }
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

            await SaveSessionAsync(session);
            return AuthResult.Ok(session);
        }
        catch
        {
            return AuthResult.Fail("Немає з'єднання з API. Запустіть сервер на http://localhost:5210.");
        }
    }

    private static async Task SaveSessionAsync(AuthResponseDto session)
    {
        if (string.IsNullOrWhiteSpace(session.AccessToken) || session.ExpiresAt is not { } expiresAt)
            throw new InvalidOperationException("Сервер не повернув сесійну авторизацію.");

        await SecureStorage.Default.SetAsync(AccessTokenKey, session.AccessToken);
        Preferences.Default.Set(UserIdPreferenceKey, session.UserId.ToString());
        Preferences.Default.Set(EmailKey, session.Email);
        Preferences.Default.Set(NameKey, session.FullName);
        Preferences.Default.Set(OnboardingKey, session.HasCompletedOnboarding);
        Preferences.Default.Set(ExpiresAtKey, expiresAt.ToUniversalTime().ToString("O"));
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
