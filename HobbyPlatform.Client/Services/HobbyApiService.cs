using System.Net.Http.Json;
using HobbyPlatform.Shared.Dtos.User;
using HobbyPlatform.Shared.Entities;
using System.Net.Http.Headers;
using HobbyPlatform.Shared.Dtos.Media;
using HobbyPlatform.Shared.Dtos.Hobbies;
using HobbyPlatform.Shared.Dtos.Community;
using HobbyPlatform.Shared.Dtos.PromoCodes;
using HobbyPlatform.Shared.Dtos.Ai;
using System.Text.Json.Serialization;

namespace HobbyPlatform.Client.Services;

public sealed record AddressSuggestionDto(string Address, double Latitude, double Longitude);

public class HobbyApiService
{
    private static readonly HttpClient PhotonHttp = CreatePhotonHttpClient();
    private readonly HttpClient _http;
    private readonly HttpClient _httpClient;

    public HobbyApiService(HttpClient http)
    {
        _http = http;
        _httpClient = http;
    }

    public async Task<List<HobbyEntity>> GetHobbiesAsync(string? search = null, Guid userId = default)
    {
        var url = "api/Hobbies";
        var query = new List<string>();
        if (!string.IsNullOrWhiteSpace(search))
            query.Add("search=" + Uri.EscapeDataString(search.Trim()));
        if (userId != Guid.Empty)
            query.Add($"userId={userId}");
        if (query.Count > 0)
            url += "?" + string.Join("&", query);

        var hobbies = await _http.GetFromJsonAsync<List<HobbyEntity>>(url, ApiHttp.Options);
        return hobbies ?? [];
    }

    public async Task<AiAdvisorResponseDto> SendAiMessageAsync(AiAdvisorRequestDto request)
    {
        try
        {
            using var timeoutCts = new CancellationTokenSource(TimeSpan.FromSeconds(35));
            using var response = await _http.PostAsJsonAsync(
                "api/AiAdvisor/chat", request, ApiHttp.Options, timeoutCts.Token);
            if (!response.IsSuccessStatusCode)
            {
                return new AiAdvisorResponseDto
                {
                    ReplyText = "Сервіс AI тимчасово недоступний. Спробуйте ще раз трохи пізніше."
                };
            }

            return await response.Content.ReadFromJsonAsync<AiAdvisorResponseDto>(
                      ApiHttp.Options, timeoutCts.Token)
                   ?? new AiAdvisorResponseDto
                   {
                       ReplyText = "Не вдалося прочитати відповідь AI. Спробуйте ще раз."
                   };
        }
        catch (OperationCanceledException)
        {
            return new AiAdvisorResponseDto
            {
                ReplyText = "Сервер не відповів вчасно. Спробуйте ще раз трохи пізніше."
            };
        }
        catch (HttpRequestException)
        {
            return new AiAdvisorResponseDto
            {
                ReplyText = "Не вдалося з'єднатися з сервером AI. Перевірте підключення."
            };
        }
    }

    public async Task<List<HobbyEntity>> GetHotEventsAsync(Guid userId = default)
    {
        return await _http.GetFromJsonAsync<List<HobbyEntity>>(
            userId == Guid.Empty ? "api/Hobbies/hot" : $"api/Hobbies/hot?userId={userId}",
            ApiHttp.Options) ?? [];
    }

    public async Task<UserPublicProfileDto?> GetPublicProfileAsync(
        Guid userId,
        Guid currentUserId = default)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var url = $"api/UserProfile/{userId}/public?currentUserId={currentUserId}";
        using var response = await _http.GetAsync(url, timeout.Token);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<UserPublicProfileDto>(
            ApiHttp.Options, timeout.Token);
    }

    public async Task<HobbyDetailsDto?> GetHobbyDetailsAsync(Guid hobbyId, Guid userId)
    {
        return await _http.GetFromJsonAsync<HobbyDetailsDto>(
            $"api/Hobbies/{hobbyId}/details?userId={userId}", ApiHttp.Options);
    }

    public async Task<List<HobbyLocationDto>> GetHobbyLocationsAsync(Guid hobbyId)
    {
        return await _http.GetFromJsonAsync<List<HobbyLocationDto>>(
            $"api/Hobbies/{hobbyId}/locations", ApiHttp.Options) ?? [];
    }

    public async Task<List<CraftPlaceDto>> GetCraftPlacesAsync()
    {
        return await _http.GetFromJsonAsync<List<CraftPlaceDto>>(
            "api/Hobbies/craft-places", ApiHttp.Options) ?? [];
    }

    public async Task<List<AddressSuggestionDto>> SearchAddressSuggestionsAsync(
        string query,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(query))
            return [];

        var url = $"https://photon.komoot.io/api/?q={Uri.EscapeDataString(query.Trim())}&limit=5";
        var response = await PhotonHttp.GetFromJsonAsync<PhotonResponse>(
            url, cancellationToken);

        return response?.Features
            .Where(feature => feature.Geometry?.Coordinates is { Length: >= 2 } &&
                feature.Properties is not null)
            .Select(feature =>
            {
                var properties = feature.Properties!;
                return new AddressSuggestionDto(
                    FormatAddress(properties),
                    feature.Geometry!.Coordinates[1],
                    feature.Geometry.Coordinates[0]);
            })
            .Where(suggestion => !string.IsNullOrWhiteSpace(suggestion.Address))
            .Take(5)
            .ToList() ?? [];
    }

    private static HttpClient CreatePhotonHttpClient()
    {
        var client = new HttpClient();
        client.DefaultRequestHeaders.UserAgent.ParseAdd("HobbyPlatform/1.0");
        return client;
    }

    private static string FormatAddress(PhotonProperties properties)
    {
        var streetAddress = string.Join(" ", new[] { properties.Street, properties.HouseNumber }
            .Where(part => !string.IsNullOrWhiteSpace(part)));
        var city = string.IsNullOrWhiteSpace(properties.City)
            ? properties.Town
            : properties.City;
        return string.Join(", ", new[] { properties.Name, streetAddress, city }
            .Where(part => !string.IsNullOrWhiteSpace(part))
            .Distinct(StringComparer.OrdinalIgnoreCase));
    }

    public async Task<(HobbyEntity? Hobby, string? Error)> CreateHobbyAsync(CreateOrUpdateHobbyDto dto)
    {
        var response = await _http.PostAsJsonAsync("api/Hobbies", dto, ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return (null, await ApiHttp.ReadErrorAsync(response));
        return (await response.Content.ReadFromJsonAsync<HobbyEntity>(ApiHttp.Options), null);
    }

    public async Task<(HobbyEntity? Hobby, string? Error)> UpdateHobbyAsync(Guid hobbyId, CreateOrUpdateHobbyDto dto)
    {
        var response = await _http.PutAsJsonAsync($"api/Hobbies/{hobbyId}", dto, ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return (null, await ApiHttp.ReadErrorAsync(response));
        return (await response.Content.ReadFromJsonAsync<HobbyEntity>(ApiHttp.Options), null);
    }

    public async Task<(bool Success, string? Error)> SubscribeAsync(
        Guid hobbyId,
        Guid userId,
        string? promoCode = null)
    {
        var url = $"api/Hobbies/{hobbyId}/subscribe?userId={userId}";
        if (!string.IsNullOrWhiteSpace(promoCode))
            url += $"&promoCode={Uri.EscapeDataString(promoCode)}";
        var response = await _http.PostAsync(url, null);
        if (!response.IsSuccessStatusCode)
            return (false, await ApiHttp.ReadErrorAsync(response));
        return (true, null);
    }

    public async Task<List<HobbyCommentEntity>> GetCommentsAsync(Guid hobbyId, Guid userId)
    {
        return await _http.GetFromJsonAsync<List<HobbyCommentEntity>>(
            $"api/Hobbies/{hobbyId}/comments?userId={userId}",
            ApiHttp.Options) ?? [];
    }

    public async Task<HobbyCommentEntity?> AddCommentAsync(Guid hobbyId, HobbyCommentDto dto)
    {
        var response = await _http.PostAsJsonAsync($"api/Hobbies/{hobbyId}/comments", dto, ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadFromJsonAsync<HobbyCommentEntity>(ApiHttp.Options);
    }

    public async Task<bool> CompleteTaskAsync(Guid taskId, Guid userId)
    {
        var response = await _http.PostAsync($"api/Progress/complete-task?userId={userId}&taskId={taskId}", null);
        return response.IsSuccessStatusCode;
    }

    public async Task<bool> ToggleFavoriteAsync(Guid hobbyId, Guid userId)
    {
        var response = await _http.PostAsync($"api/Hobbies/{hobbyId}/favorite?userId={userId}", null);
        return response.IsSuccessStatusCode;
    }

    public async Task<double?> RateHobbyAsync(Guid hobbyId, Guid userId, int rating)
    {
        var response = await _http.PostAsJsonAsync(
            $"api/Hobbies/{hobbyId}/rating",
            new HobbyRatingDto { UserId = userId, Rating = rating },
            ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return null;
        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, double>>(ApiHttp.Options);
        return result is not null && result.TryGetValue("averageRating", out var value) ? value : null;
    }

    public async Task<bool> UpdateCommentAsync(Guid commentId, UpdateCommentDto dto)
    {
        var response = await _http.PutAsJsonAsync($"api/Hobbies/comments/{commentId}", dto, ApiHttp.Options);
        return response.IsSuccessStatusCode;
    }

    public async Task<HobbyCommentEntity?> ReplyToCommentAsync(
        Guid hobbyId, Guid parentCommentId, ReplyCommentDto dto)
    {
        var response = await _http.PostAsJsonAsync(
            $"api/Hobbies/{hobbyId}/comments/{parentCommentId}/replies",
            dto,
            ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadFromJsonAsync<HobbyCommentEntity>(ApiHttp.Options);
    }

    public async Task<List<HobbyEntity>> GetCreatedHobbiesAsync(Guid userId)
    {
        return await _http.GetFromJsonAsync<List<HobbyEntity>>(
            $"api/Hobbies/created/{userId}", ApiHttp.Options) ?? [];
    }

    public async Task<List<SubscribedHobbyDto>> GetSubscribedHobbiesAsync(Guid userId)
    {
        return await _http.GetFromJsonAsync<List<SubscribedHobbyDto>>(
            $"api/Hobbies/subscribed/{userId}", ApiHttp.Options) ?? [];
    }

    public async Task<List<HobbyEntity>> GetFavoriteHobbiesAsync(Guid userId)
    {
        return await _http.GetFromJsonAsync<List<HobbyEntity>>(
            $"api/Hobbies/favorites/{userId}", ApiHttp.Options) ?? [];
    }

    public async Task<ProgressStatsDto?> GetProgressStatsAsync(Guid userId)
    {
        return await _http.GetFromJsonAsync<ProgressStatsDto>(
            $"api/Progress/stats/{userId}", ApiHttp.Options);
    }

    public async Task<List<UserPromoCodeEntity>> GetUserPromoCodesAsync(Guid userId)
    {
        return await _http.GetFromJsonAsync<List<UserPromoCodeEntity>>(
            $"api/PromoCodes/user/{userId}", ApiHttp.Options) ?? [];
    }

    public async Task<(int DiscountPercent, string? Error)> ValidatePromoCodeAsync(
        Guid userId, string code, Guid hobbyId)
    {
        var response = await _http.PostAsJsonAsync("api/PromoCodes/validate",
            new ValidatePromoCodeDto { UserId = userId, Code = code, HobbyId = hobbyId },
            ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return (0, await ApiHttp.ReadErrorAsync(response));
        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, int>>(ApiHttp.Options);
        return result is not null && result.TryGetValue("discountPercent", out var discount)
            ? (discount, null)
            : (0, "Сервер не повернув знижку");
    }

    public async Task<bool> ApplyPromoCodeAsync(Guid userId, string code, Guid hobbyId)
    {
        var response = await _http.PostAsJsonAsync("api/PromoCodes/apply",
            new ApplyPromoCodeDto { UserId = userId, Code = code, HobbyId = hobbyId },
            ApiHttp.Options);
        return response.IsSuccessStatusCode;
    }

    private sealed class PhotonResponse
    {
        [JsonPropertyName("features")]
        public List<PhotonFeature> Features { get; set; } = [];
    }

    private sealed class PhotonFeature
    {
        [JsonPropertyName("properties")]
        public PhotonProperties? Properties { get; set; }

        [JsonPropertyName("geometry")]
        public PhotonGeometry? Geometry { get; set; }
    }

    private sealed class PhotonProperties
    {
        [JsonPropertyName("city")]
        public string? City { get; set; }

        [JsonPropertyName("town")]
        public string? Town { get; set; }

        [JsonPropertyName("street")]
        public string? Street { get; set; }

        [JsonPropertyName("housenumber")]
        public string? HouseNumber { get; set; }

        [JsonPropertyName("name")]
        public string? Name { get; set; }
    }

    private sealed class PhotonGeometry
    {
        [JsonPropertyName("coordinates")]
        public double[] Coordinates { get; set; } = [];
    }

    public async Task<List<CommunityPostDto>> GetCommunityPostsAsync(Guid userId)
    {
        return await _http.GetFromJsonAsync<List<CommunityPostDto>>(
            $"api/Community?userId={userId}", ApiHttp.Options) ?? [];
    }

    public async Task<CommunityPostDto?> CreateCommunityPostAsync(CreateProjectDto dto)
    {
        var response = await _http.PostAsJsonAsync("api/Community", dto, ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadFromJsonAsync<CommunityPostDto>(ApiHttp.Options);
    }

    public async Task<UserFollowStatusDto?> FollowUserAsync(Guid userId, Guid currentUserId)
    {
        var response = await _http.PostAsync(
            $"api/UserProfile/{userId}/follow?currentUserId={currentUserId}", null);
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadFromJsonAsync<UserFollowStatusDto>(ApiHttp.Options);
    }

    public async Task<UserFollowStatusDto?> UnfollowUserAsync(Guid userId, Guid currentUserId)
    {
        var response = await _http.DeleteAsync(
            $"api/UserProfile/{userId}/follow?currentUserId={currentUserId}");
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadFromJsonAsync<UserFollowStatusDto>(ApiHttp.Options);
    }

    public async Task<List<DirectMessageDto>> GetDirectMessagesAsync(Guid userId, Guid currentUserId)
    {
        return await _http.GetFromJsonAsync<List<DirectMessageDto>>(
            $"api/UserProfile/{userId}/messages?currentUserId={currentUserId}",
            ApiHttp.Options) ?? [];
    }

    public async Task<DirectMessageDto?> SendDirectMessageAsync(
        Guid userId,
        Guid currentUserId,
        string text)
    {
        var response = await _http.PostAsJsonAsync(
            $"api/UserProfile/{userId}/messages?currentUserId={currentUserId}",
            new SendDirectMessageDto { SenderId = currentUserId, Text = text },
            ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadFromJsonAsync<DirectMessageDto>(ApiHttp.Options);
    }

    public async Task<CommunityLikeStatusDto?> ToggleCommunityLikeAsync(Guid projectId, Guid userId)
    {
        var response = await _http.PostAsync($"api/Community/{projectId}/like?userId={userId}", null);
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadFromJsonAsync<CommunityLikeStatusDto>(ApiHttp.Options);
    }

    public async Task<ProjectCommentEntity?> AddCommunityCommentAsync(
        Guid projectId, CreateProjectCommentDto dto)
    {
        var response = await _http.PostAsJsonAsync(
            $"api/Community/{projectId}/comments", dto, ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadFromJsonAsync<ProjectCommentEntity>(ApiHttp.Options);
    }

    public async Task<bool> UpdateCommunityPostAsync(Guid projectId, UpdateProjectDto dto)
    {
        var response = await _http.PutAsJsonAsync(
            $"api/Community/{projectId}", dto, ApiHttp.Options);
        return response.IsSuccessStatusCode;
    }

    public async Task<List<CommunityPostDto>> GetUserCommunityPostsAsync(
        Guid userId,
        Guid currentUserId = default)
    {
        return await _http.GetFromJsonAsync<List<CommunityPostDto>>(
            $"api/Community/user/{userId}?currentUserId={(currentUserId == Guid.Empty ? userId : currentUserId)}",
            ApiHttp.Options) ?? [];
    }

    public async Task<string?> SaveOnboardingAsync(SaveOnboardingDto dto)
    {
        var response = await _http.PostAsJsonAsync("api/UserProfile/onboarding", dto, ApiHttp.Options);
        if (response.IsSuccessStatusCode)
            return null;

        return await ApiHttp.ReadErrorAsync(response);
    }

    public async Task<UserEntity?> GetProfileAsync(Guid userId)
    {
        var response = await _http.GetAsync($"api/UserProfile/{userId}");
        if (!response.IsSuccessStatusCode)
            return null;

        return await response.Content.ReadFromJsonAsync<UserEntity>(ApiHttp.Options);
    }

    public async Task<(UserEntity? Profile, string? Error)> UpdateProfileAsync(Guid userId, UpdateProfileDto dto)
    {
        var response = await _http.PutAsJsonAsync($"api/UserProfile/{userId}", dto, ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return (null, await ApiHttp.ReadErrorAsync(response));

        var profile = await response.Content.ReadFromJsonAsync<UserEntity>(ApiHttp.Options);
        return (profile, null);
    }
    public async Task<List<UserMediaDto>> GetUserMediaAsync(Guid userId)
{
    try
    {
        var items = await _httpClient.GetFromJsonAsync<List<UserMediaDto>>($"api/Media/user/{userId}");
        return items ?? new List<UserMediaDto>();
    }
    catch
    {
        return new List<UserMediaDto>();
    }
}

public async Task<UserMediaDto?> UploadMediaAsync(Guid userId, FileResult file, string? caption = null)
{
    using var content = new MultipartFormDataContent();
    await using var stream = await file.OpenReadAsync();
    using var streamContent = new StreamContent(stream);
    var contentType = file.ContentType;
    if (string.IsNullOrWhiteSpace(contentType))
    {
        var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
        contentType = extension switch
        {
            ".mp4" or ".mov" => "video/" + (extension == ".mov" ? "quicktime" : "mp4"),
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".gif" => "image/gif",
            _ => "application/octet-stream"
        };
    }
    streamContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);

    content.Add(streamContent, "file", file.FileName);
    content.Add(new StringContent(userId.ToString()), "userId");
    content.Add(new StringContent(contentType), "contentType");
    if (!string.IsNullOrWhiteSpace(caption))
        content.Add(new StringContent(caption), "caption");

    var response = await _httpClient.PostAsync(
        $"api/Media/upload?userId={Uri.EscapeDataString(userId.ToString())}",
        content);
    if (!response.IsSuccessStatusCode)
    {
        var serverError = await response.Content.ReadAsStringAsync();
        throw new InvalidOperationException(
            string.IsNullOrWhiteSpace(serverError)
                ? $"Сервер повернув помилку {(int)response.StatusCode} ({response.ReasonPhrase})."
                : serverError);
    }

    return await response.Content.ReadFromJsonAsync<UserMediaDto>();
}

public async Task<string?> UploadAvatarAsync(Guid userId, FileResult file)
{
    try
    {
        using var content = new MultipartFormDataContent();
        await using var stream = await file.OpenReadAsync();
        using var streamContent = new StreamContent(stream);
        var contentType = file.ContentType;
        if (string.IsNullOrWhiteSpace(contentType))
        {
            var extension = Path.GetExtension(file.FileName).ToLowerInvariant();
            contentType = extension switch
            {
                ".jpg" or ".jpeg" => "image/jpeg",
                ".png" => "image/png",
                ".gif" => "image/gif",
                ".webp" => "image/webp",
                _ => "application/octet-stream"
            };
        }
        streamContent.Headers.ContentType = new MediaTypeHeaderValue(contentType);

        content.Add(streamContent, "file", file.FileName);

        var response = await _httpClient.PostAsync($"api/Media/avatar/{userId}", content);
        if (!response.IsSuccessStatusCode) return null;

        var result = await response.Content.ReadFromJsonAsync<Dictionary<string, string>>();
        return result != null && result.TryGetValue("avatarUrl", out var url) ? url : null;
    }
    catch
    {
        return null;
    }
}

public async Task<bool> DeleteMediaAsync(Guid mediaId)
{
    try
    {
        var response = await _httpClient.DeleteAsync($"api/Media/{mediaId}");
        return response.IsSuccessStatusCode;
    }
    catch
    {
        return false;
    }
}

    public sealed class ProgressStatsDto
    {
        public int Level { get; set; }
        public int TotalXp { get; set; }
        public double ProgressToNextLevel { get; set; }
        public int CompletedTasks { get; set; }
    }
}
