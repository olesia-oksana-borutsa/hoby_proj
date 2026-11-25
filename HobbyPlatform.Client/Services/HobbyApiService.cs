using System.Net.Http.Json;
using HobbyPlatform.Shared.Dtos.User;
using HobbyPlatform.Shared.Entities;
using System.Net.Http.Headers;
using HobbyPlatform.Shared.Dtos.Media;
using HobbyPlatform.Shared.Dtos.Hobbies;
using HobbyPlatform.Shared.Dtos.Community;
using HobbyPlatform.Shared.Dtos.PromoCodes;

namespace HobbyPlatform.Client.Services;

public class HobbyApiService
{
    private readonly HttpClient _http;
    private readonly HttpClient _httpClient;

    public HobbyApiService(HttpClient http)
    {
        _http = http;
        _httpClient = http;
    }

    public async Task<List<HobbyEntity>> GetHobbiesAsync(string? search = null)
    {
        var url = "api/Hobbies";
        if (!string.IsNullOrWhiteSpace(search))
            url += "?search=" + Uri.EscapeDataString(search.Trim());

        var hobbies = await _http.GetFromJsonAsync<List<HobbyEntity>>(url, ApiHttp.Options);
        return hobbies ?? [];
    }

    public async Task<List<HobbyEntity>> GetHotEventsAsync()
    {
        return await _http.GetFromJsonAsync<List<HobbyEntity>>(
            "api/Hobbies/hot", ApiHttp.Options) ?? [];
    }

    public async Task<HobbyDetailsDto?> GetHobbyDetailsAsync(Guid hobbyId, Guid userId)
    {
        return await _http.GetFromJsonAsync<HobbyDetailsDto>(
            $"api/Hobbies/{hobbyId}/details?userId={userId}", ApiHttp.Options);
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

    public async Task<bool> SubscribeAsync(Guid hobbyId, Guid userId)
    {
        var response = await _http.PostAsync($"api/Hobbies/{hobbyId}/subscribe?userId={userId}", null);
        return response.IsSuccessStatusCode;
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

    public async Task<List<CommunityPostDto>> GetCommunityPostsAsync(Guid userId)
    {
        return await _http.GetFromJsonAsync<List<CommunityPostDto>>(
            $"api/Community?userId={userId}", ApiHttp.Options) ?? [];
    }

    public async Task<UserProjectEntity?> CreateCommunityPostAsync(CreateProjectDto dto)
    {
        var response = await _http.PostAsJsonAsync("api/Community", dto, ApiHttp.Options);
        if (!response.IsSuccessStatusCode)
            return null;
        return await response.Content.ReadFromJsonAsync<UserProjectEntity>(ApiHttp.Options);
    }

    public async Task<bool> ToggleCommunityLikeAsync(Guid projectId, Guid userId)
    {
        var response = await _http.PostAsync($"api/Community/{projectId}/like?userId={userId}", null);
        return response.IsSuccessStatusCode;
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

    public async Task<List<CommunityPostDto>> GetUserCommunityPostsAsync(Guid userId)
    {
        return await _http.GetFromJsonAsync<List<CommunityPostDto>>(
            $"api/Community/user/{userId}", ApiHttp.Options) ?? [];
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
