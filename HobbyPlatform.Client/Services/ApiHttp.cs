using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace HobbyPlatform.Client.Services;

internal static class ApiHttp
{
    public static readonly JsonSerializerOptions Options = new(JsonSerializerDefaults.Web);

    public static async Task<string> ReadErrorAsync(HttpResponseMessage response)
    {
        try
        {
            var payload = await response.Content.ReadFromJsonAsync<ApiError>(Options);
            if (!string.IsNullOrWhiteSpace(payload?.Message))
                return payload.Message;
        }
        catch
        {
            // Відповідь без JSON-тіла, наприклад порожній 401.
        }

        return response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Невірний email або пароль",
            HttpStatusCode.NotFound => "Запис не знайдено",
            _ => "Не вдалося виконати запит. Перевірте, чи запущено API."
        };
    }

    private sealed class ApiError
    {
        public string? Message { get; set; }
    }
}
