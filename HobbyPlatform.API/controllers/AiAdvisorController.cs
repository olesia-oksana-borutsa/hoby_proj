using System.Text.Json;
using System.Text.Json.Serialization;
using System.Net;
using System.Net.Http.Json;
using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Dtos.Ai;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class AiAdvisorController : ControllerBase
{
    private static readonly string[] PreferredGeminiModels =
    [
        "gemini-2.5-flash-lite",
        "gemini-3.1-flash-lite",
        "gemini-3.5-flash-lite",
        "gemini-3-flash-preview",
        "gemini-3.8-flash",
        "gemini-flash-latest"
    ];

    private static readonly string[][] InterestKeywordGroups =
    [
        ["хліб", "заквас", "випіч", "пекар", "пекти", "тіст"],
        ["писанк", "писанкар"],
        ["гончар", "керамік", "глина", "ліплен"],
        ["фортепіан", "піан", "клавіш", "музик", "сопіл", "інструмент"],
        ["вишив", "вишивк", "вишиван"],
        ["в'яз", "в’яз", "плетін", "гачк", "спиц", "рукоділ"],
        ["акварел", "скетч", "малюван", "малювати", "рисув"],
        ["садів", "рослин", "город", "квіт"],
        ["фотограф", "знім", "камера"],
        ["програмув", "код", "розроб", "3d", "дизайн"],
        ["спорт", "рух", "тренув", "біг", "танц"]
    ];

    private static readonly SemaphoreSlim GeminiModelsCacheLock = new(1, 1);
    private static GeminiModel[]? _cachedGeminiModels;

    private readonly AppDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AiAdvisorController> _logger;

    public AiAdvisorController(
        AppDbContext context,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration,
        ILogger<AiAdvisorController> logger)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
        _logger = logger;
    }

    [HttpPost("chat")]
    public async Task<ActionResult<AiAdvisorResponseDto>> Chat(AiAdvisorRequestDto request)
    {
        var hobbies = await _context.Hobbies
            .AsNoTracking()
            .Where(h => h.IsCourse || h.IsWorkshop)
            .ToListAsync();

        var apiKey = _configuration["Gemini:ApiKey"];
        if (string.IsNullOrWhiteSpace(apiKey))
            return Ok(CreateFallback(request, hobbies));

        try
        {
            var courseCatalog = hobbies.Select(h => new
            {
                id = h.Id,
                title = h.Title,
                category = h.Category,
                format = h.Format,
                description = h.Description,
                estimatedMonthlyCost = h.EstimatedMonthlyCost,
                isCourse = h.IsCourse,
                isWorkshop = h.IsWorkshop,
                isOffline = h.IsOffline
            });

            var systemInstruction =
                "Тебе звати Тося. Ти — дружня, щира українськомовна наставниця у світі творчості та хобі. " +
                "Звертайся до користувача на «ти» або тепло й природно, без канцеляриту. " +
                "Працюй лише з переданим каталогом курсів та майстер-класів. " +
                "Якщо IsQuizMode == true, проведи короткий інтерактивний тест рівно з 4 запитань " +
                "по одному на крок (QuizStep від 0 до 3), для кожного запитання дай 3-4 короткі " +
                "варіанти відповіді у quickReplies. На кроках QuizStep 0-3 recommendedHobbyIds " +
                "ЗАВЖДИ має бути порожнім масивом []. Лише коли QuizStep >= 4, проаналізуй усі " +
                "попередні відповіді користувача та обери 1-3 найближчі до інтересів активності з каталогу. " +
                "У вільному чаті рекомендуй 1-2 активності (курси або майстер-класи) лише якщо користувач прямо просить пораду або " +
                "підбір. Якщо каталог містить активності, обери найближчі за темою, категорією чи форматом; " +
                "не стверджуй, що каталог порожній, якщо в ньому є активності. " +
                "У recommendedHobbyIds повертай тільки точні Id (Guid) активностей із переданого каталогу, " +
                "ніколи не вигадуй ідентифікатори. " +
                $"Поточний QuizStep: {Math.Clamp(request.QuizStep, 0, 4)}. " +
                $"IsQuizMode: {request.IsQuizMode.ToString().ToLowerInvariant()}. " +
                $"Каталог: {JsonSerializer.Serialize(courseCatalog)} " +
                "Завжди повертай лише чистий JSON без markdown: " +
                "{\"replyText\":\"...\",\"quickReplies\":[\"...\"],\"recommendedHobbyIds\":[\"guid\"]}";

            var contents = request.History.Select(message => new
            {
                role = message.Role == "model" ? "model" : "user",
                parts = new[] { new { text = message.Text } }
            }).ToList();

            var payload = new
            {
                systemInstruction = new { parts = new[] { new { text = systemInstruction } } },
                contents,
                generationConfig = new
                {
                    responseMimeType = "application/json",
                    temperature = 0.7
                }
            };

            var client = _httpClientFactory.CreateClient();
            using var listModelsCts =
                CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted);
            listModelsCts.CancelAfter(TimeSpan.FromSeconds(7));
            var availableModels = await GetAvailableGeminiModelsAsync(
                client, apiKey, listModelsCts.Token);
            var modelNames = FindGenerateContentModels(availableModels);
            string? responseBody = null;
            foreach (var modelName in modelNames)
            {
                using var attemptCts =
                    CancellationTokenSource.CreateLinkedTokenSource(HttpContext.RequestAborted);
                attemptCts.CancelAfter(TimeSpan.FromSeconds(7));

                try
                {
                    using var modelRequest = CreateGenerateContentRequest(modelName, apiKey, payload);
                    using var modelResponse = await client.SendAsync(modelRequest, attemptCts.Token);
                    var attemptedResponseBody =
                        await modelResponse.Content.ReadAsStringAsync(attemptCts.Token);
                    if (modelResponse.IsSuccessStatusCode)
                    {
                        responseBody = attemptedResponseBody;
                        break;
                    }

                    LogGeminiError(modelName, modelResponse.StatusCode, attemptedResponseBody);
                }
                catch (OperationCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested)
                {
                    _logger.LogWarning(
                        "Gemini model {ModelName} exceeded its 7-second attempt timeout; trying the next model.",
                        modelName);
                }
                catch (HttpRequestException exception)
                {
                    _logger.LogWarning(exception,
                        "Gemini model {ModelName} request failed; trying the next model.",
                        modelName);
                }
            }

            if (responseBody is null)
                return Ok(CreateFallback(request, hobbies,
                    "Зараз підберу варіанти за твоїми вподобаннями з нашого каталогу!"));

            var text = ExtractGeneratedText(responseBody);

            if (string.IsNullOrWhiteSpace(text))
                return Ok(CreateFallback(request, hobbies));

            GeminiResult? parsed;
            try
            {
                parsed = JsonSerializer.Deserialize<GeminiResult>(text,
                    new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            }
            catch (JsonException)
            {
                return Ok(CreateFallback(request, hobbies));
            }

            if (parsed is null)
                return Ok(CreateFallback(request, hobbies));

            var shouldRecommend = request.IsQuizMode
                ? request.QuizStep >= 4
                : IsRecommendationRequest(request);
            var recommendedIds = parsed.RecommendedHobbyIds ?? [];
            var hobbyById = hobbies.ToDictionary(hobby => hobby.Id);
            List<HobbyCardDto> recommended = shouldRecommend
                ? recommendedIds
                    .Distinct()
                    .Where(hobbyById.ContainsKey)
                    .Take(3)
                    .Select(id => ToCard(hobbyById[id]))
                    .ToList()
                : [];

            if (shouldRecommend && recommended.Count == 0)
                recommended = FindRelevant(hobbies, request, parsed.ReplyText, 3)
                    .Select(ToCard)
                    .ToList();

            var replyText = string.IsNullOrWhiteSpace(parsed.ReplyText)
                ? "Ось кілька ідей з нашого каталогу."
                : parsed.ReplyText;
            if (shouldRecommend && recommended.Count == 0 && hobbies.Count == 0)
                replyText += " Поки що в каталозі немає курсу, який достатньо точно відповідає твоїм вподобанням.";

            return Ok(new AiAdvisorResponseDto
            {
                ReplyText = replyText,
                QuickReplies = (parsed.QuickReplies ?? [])
                    .Where(x => !string.IsNullOrWhiteSpace(x)).Take(4).ToList(),
                RecommendedHobbies = recommended
            });
        }
        catch (HttpRequestException)
        {
            _logger.LogWarning("Gemini request failed; returning local hobby recommendations.");
            return Ok(CreateFallback(request, hobbies,
                "З'єднання з AI тимчасово перервано, тому пропоную варіанти безпосередньо з каталогу."));
        }
        catch (OperationCanceledException)
        {
            _logger.LogWarning("Gemini ListModels request timed out; returning local hobby recommendations.");
            return Ok(CreateFallback(request, hobbies,
                "Зараз підберу варіанти за твоїми вподобаннями з нашого каталогу!"));
        }
    }

    private async Task<GeminiModel[]> GetAvailableGeminiModelsAsync(
        HttpClient client,
        string apiKey,
        CancellationToken cancellationToken)
    {
        var cachedModels = Volatile.Read(ref _cachedGeminiModels);
        if (cachedModels is not null)
            return cachedModels;

        await GeminiModelsCacheLock.WaitAsync(cancellationToken);
        try
        {
            cachedModels = Volatile.Read(ref _cachedGeminiModels);
            if (cachedModels is not null)
                return cachedModels;

            using var modelsRequest = new HttpRequestMessage(
                HttpMethod.Get,
                "https://generativelanguage.googleapis.com/v1beta/models");
            modelsRequest.Headers.Add("x-goog-api-key", apiKey);
            using var modelsResponse = await client.SendAsync(modelsRequest, cancellationToken);
            var responseBody = await modelsResponse.Content.ReadAsStringAsync(cancellationToken);
            if (!modelsResponse.IsSuccessStatusCode)
            {
                LogGeminiError("models listing", modelsResponse.StatusCode, responseBody);
                return [];
            }

            try
            {
                cachedModels = ParseGeminiModels(responseBody);
            }
            catch (JsonException exception)
            {
                _logger.LogWarning(exception, "Gemini ListModels returned invalid JSON.");
                return [];
            }

            Volatile.Write(ref _cachedGeminiModels, cachedModels);
            _logger.LogInformation(
                "Gemini models available to the configured key: {ModelNames}",
                string.Join(", ", cachedModels.Select(model => model.Name)));
            return cachedModels;
        }
        finally
        {
            GeminiModelsCacheLock.Release();
        }
    }

    private static HttpRequestMessage CreateGenerateContentRequest(
        string modelName,
        string apiKey,
        object payload)
    {
        var request = new HttpRequestMessage(
            HttpMethod.Post,
            $"https://generativelanguage.googleapis.com/v1beta/models/{modelName}:generateContent")
        {
            Content = JsonContent.Create(payload)
        };
        request.Headers.Add("x-goog-api-key", apiKey);
        return request;
    }

    private void LogGeminiError(string operation, HttpStatusCode statusCode, string responseBody)
    {
        _logger.LogWarning(
            "Gemini API request for {Operation} returned HTTP {StatusCode}. Response body: {ResponseBody}",
            operation,
            (int)statusCode,
            responseBody);
    }

    private static GeminiModel[] ParseGeminiModels(string responseBody)
    {
        using var document = JsonDocument.Parse(responseBody);
        if (!document.RootElement.TryGetProperty("models", out var models) ||
            models.ValueKind != JsonValueKind.Array)
            return [];

        return models.EnumerateArray()
            .Where(model =>
                model.TryGetProperty("name", out var name) &&
                name.ValueKind == JsonValueKind.String)
            .Select(model => new GeminiModel(
                model.GetProperty("name").GetString()!,
                model.TryGetProperty("supportedGenerationMethods", out var methods) &&
                    methods.ValueKind == JsonValueKind.Array
                    ? methods.EnumerateArray()
                        .Where(method => method.ValueKind == JsonValueKind.String)
                        .Select(method => method.GetString()!)
                        .ToArray()
                    : []))
            .ToArray();
    }

    private static List<string> FindGenerateContentModels(IReadOnlyList<GeminiModel> models)
    {
        var availableModels = models
            .Where(model => model.SupportedGenerationMethods.Contains(
                "generateContent", StringComparer.Ordinal))
            .Where(model => !IsUnsupportedGeminiModel(model.Name))
            .Select(model => NormalizeModelName(model.Name))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        var selected = new List<string>();

        foreach (var preferredName in PreferredGeminiModels)
        {
            var match = availableModels.FirstOrDefault(modelName =>
                modelName.Equals(preferredName, StringComparison.OrdinalIgnoreCase) ||
                modelName.StartsWith(preferredName + "-", StringComparison.OrdinalIgnoreCase));
            if (match is not null && !selected.Contains(match, StringComparer.OrdinalIgnoreCase))
                selected.Add(match);
        }

        foreach (var modelName in availableModels.Where(name =>
                     name.Contains("flash", StringComparison.OrdinalIgnoreCase)))
        {
            if (!selected.Contains(modelName, StringComparer.OrdinalIgnoreCase))
                selected.Add(modelName);
        }

        return selected.Take(3).ToList();
    }

    private static bool IsUnsupportedGeminiModel(string name)
    {
        var modelName = NormalizeModelName(name);
        if (modelName.StartsWith("gemini-2.5-flash-lite", StringComparison.OrdinalIgnoreCase))
            return false;

        return modelName.StartsWith("gemini-1.0", StringComparison.OrdinalIgnoreCase) ||
               modelName.StartsWith("gemini-1.5", StringComparison.OrdinalIgnoreCase) ||
               modelName.StartsWith("gemini-2.0", StringComparison.OrdinalIgnoreCase) ||
               modelName.StartsWith("gemini-2.5", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeModelName(string name) =>
        name.StartsWith("models/", StringComparison.Ordinal)
            ? name["models/".Length..]
            : name;

    private static string? ExtractGeneratedText(string responseBody)
    {
        try
        {
            using var document = JsonDocument.Parse(responseBody);
            if (document.RootElement.ValueKind != JsonValueKind.Object ||
                !document.RootElement.TryGetProperty("candidates", out var candidates) ||
                candidates.ValueKind != JsonValueKind.Array ||
                candidates.GetArrayLength() == 0)
                return null;

            var candidate = candidates[0];
            if (candidate.ValueKind != JsonValueKind.Object)
                return null;
            if (!candidate.TryGetProperty("content", out var content) ||
                content.ValueKind != JsonValueKind.Object ||
                !content.TryGetProperty("parts", out var parts) ||
                parts.ValueKind != JsonValueKind.Array ||
                parts.GetArrayLength() == 0 ||
                parts[0].ValueKind != JsonValueKind.Object ||
                !parts[0].TryGetProperty("text", out var text) ||
                text.ValueKind != JsonValueKind.String)
                return null;

            return text.GetString();
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record GeminiModel(string Name, string[] SupportedGenerationMethods);

    private static AiAdvisorResponseDto CreateFallback(
        AiAdvisorRequestDto request,
        IReadOnlyList<HobbyEntity> hobbies,
        string? message = null)
    {
        if (request.IsQuizMode && request.QuizStep < 4)
        {
            var quizPrompt = Math.Clamp(request.QuizStep, 0, 3) switch
            {
                0 => ("Що вам найбільше подобається робити у вільний час?",
                    new List<string> { "Створювати руками", "Вивчати нове", "Рухатися й бути активним", "Проводити час із людьми" }),
                1 => ("Який формат занять вам комфортніший?",
                    new List<string> { "Спокійно вдома", "На свіжому повітрі", "У невеликій групі", "Самостійно онлайн" }),
                2 => ("Який темп заняття вам до душі?",
                    new List<string> { "Неквапливий і розслаблений", "Енергійний", "Зосереджений на результаті", "Хочу спробувати різне" }),
                _ => ("Що хотіли б отримати від нового хобі?",
                    new List<string> { "Створити щось власноруч", "Нові навички", "Більше руху", "Нові знайомства" })
            };

            return new AiAdvisorResponseDto
            {
                ReplyText = $"Проведу короткий тест самостійно. {quizPrompt.Item1}",
                QuickReplies = quizPrompt.Item2
            };
        }

        var shouldRecommend = request.IsQuizMode
            ? request.QuizStep >= 4
            : IsRecommendationRequest(request);
        IReadOnlyList<HobbyEntity> relevant = shouldRecommend
            ? FindRelevant(hobbies, request, null, 3)
            : [];
        var fallbackReply = message ??
            (shouldRecommend
                ? relevant.Count > 0
                    ? "Ось заняття з нашого каталогу, які найкраще відповідають твоїм відповідям."
                    : "Поки що в нашому каталозі немає активності, яка відповідає твоїм вподобанням."
                : "Привіт! Розкажи, що тобі подобається, або пройди короткий тест — я допоможу знайти напрямок.");
        if (shouldRecommend && relevant.Count == 0 && hobbies.Count == 0)
            fallbackReply = "Поки що в нашому каталозі немає активностей для рекомендації.";

        return new AiAdvisorResponseDto
        {
            ReplyText = fallbackReply,
            RecommendedHobbies = relevant.Select(ToCard).ToList()
        };
    }

    private static bool IsRecommendationRequest(AiAdvisorRequestDto request)
    {
        var text = string.Join(" ",
            request.History.Where(message => message.Role == "user").Select(message => message.Text))
            .ToLowerInvariant();
        return text.Contains("підіб") || text.Contains("рекоменд") ||
               text.Contains("порад") || text.Contains("знайди хоб") ||
               text.Contains("яке хобі") || text.Contains("який курс");
    }

    private static IReadOnlyList<HobbyEntity> FindRelevant(
        IReadOnlyList<HobbyEntity> hobbies,
        AiAdvisorRequestDto request,
        string? responseText,
        int take)
    {
        var userText = string.Join(" ",
            request.History.Where(message => message.Role == "user").Select(message => message.Text))
            .ToLowerInvariant();
        var recommendationText = $"{userText} {responseText}".ToLowerInvariant();
        var words = recommendationText.Split(
                [' ', ',', '.', '!', '?', ';', ':', '-', '—', '\n', '\r'],
                StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Length >= 4)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return hobbies
            .Select(h => new
            {
                Hobby = h,
                SearchText = $"{h.Title} {h.Category} {h.Description} {h.ActivityType} " +
                             $"{h.Format} {h.LocationAddress}".ToLowerInvariant()
            })
            .Select(item => new
            {
                item.Hobby,
                Score = words.Count(item.SearchText.Contains) +
                        GetKeywordGroupMatchScore(item.SearchText, recommendationText) +
                        GetPreferenceMatchScore(item.Hobby, userText) * 2 +
                        GetFormatMatchScore(item.Hobby, userText)
            })
            .OrderByDescending(item => item.Score)
            .ThenBy(item => item.Hobby.StartDate ?? DateTime.MaxValue)
            .ThenBy(item => item.Hobby.Title)
            .Select(item => item.Hobby)
            .Take(take)
            .ToList();
    }

    private static int GetKeywordGroupMatchScore(string hobbyText, string recommendationText)
    {
        var score = 0;
        foreach (var group in InterestKeywordGroups)
        {
            if (group.Any(term => recommendationText.Contains(term, StringComparison.Ordinal)) &&
                group.Any(term => hobbyText.Contains(term, StringComparison.Ordinal)))
                score += 4;
        }
        return score;
    }

    private static int GetPreferenceMatchScore(HobbyEntity hobby, string userText)
    {
        var hobbyText = $"{hobby.Title} {hobby.Category} {hobby.Description}".ToLowerInvariant();
        var score = 0;

        if (ContainsAny(userText, "гончар", "керамік", "глина", "ліплен") &&
            ContainsAny(hobbyText, "гончар", "керамік", "глина", "ліплен"))
            score += 3;
        if (ContainsAny(userText, "акварел", "скетч", "малюван", "малювати", "рисув") &&
            ContainsAny(hobbyText, "акварел", "скетч", "малюван", "малювати", "рисув"))
            score += 3;
        if (ContainsAny(userText, "сопіл", "музик", "мелод", "інструмент") &&
            ContainsAny(hobbyText, "сопіл", "музик", "мелод", "інструмент"))
            score += 3;
        if (ContainsAny(userText, "фортепіан", "піан", "клавіш") &&
            ContainsAny(hobbyText, "фортепіан", "піан", "клавіш", "музик"))
            score += 3;
        if (ContainsAny(userText, "випіч", "хліб", "заквас", "пекти", "кулінар") &&
            ContainsAny(hobbyText, "випіч", "хліб", "заквас", "пекти", "кулінар"))
            score += 3;
        if (ContainsAny(userText, "писанк") && ContainsAny(hobbyText, "писанк"))
            score += 3;
        if (ContainsAny(userText, "вишив") && ContainsAny(hobbyText, "вишив"))
            score += 3;
        if (ContainsAny(userText, "в'яз", "в’яз", "плетін", "гачк", "спиц") &&
            ContainsAny(hobbyText, "в'яз", "в’яз", "плетін", "гачк", "спиц", "рукоділ"))
            score += 3;
        if (ContainsAny(userText, "власноруч", "рукоділ", "майструвати") &&
            ContainsAny(hobbyText, "власноруч", "рукоділ", "майструвати", "плетін", "вишив"))
            score++;
        if (ContainsAny(userText, "спорт", "рух", "тренув", "біг", "активн") &&
            ContainsAny(hobbyText, "спорт", "рух", "тренув", "біг", "активн"))
            score += 3;
        if (ContainsAny(userText, "програмув", "програмування", "код", "розробк") &&
            ContainsAny(hobbyText, "програмування", "програмув", "написання коду", "розробка"))
            score += 3;
        if (ContainsAny(userText, "спокійн", "релакс", "некваплив") &&
            hobby.ActivityType.Contains("Calm", StringComparison.OrdinalIgnoreCase))
            score++;

        return score;
    }

    private static int GetFormatMatchScore(HobbyEntity hobby, string userText)
    {
        var formatText = $"{hobby.Format} {hobby.IsOffline}".ToLowerInvariant();
        var score = 0;
        if (ContainsAny(userText, "онлайн", "вдома", "дома", "самостійно") &&
            ContainsAny(formatText, "online", "онлайн", "індивідуально"))
            score++;
        if (ContainsAny(userText, "офлайн", "групі", "з людьми", "студії", "на свіжому повітрі") &&
            (hobby.IsOffline || ContainsAny(formatText, "offline", "офлайн", "групі")))
            score++;
        return score;
    }

    private static bool ContainsAny(string text, params string[] terms) =>
        terms.Any(term => text.Contains(term, StringComparison.OrdinalIgnoreCase));

    private static HobbyCardDto ToCard(HobbyEntity h) => new()
    {
        Id = h.Id,
        Title = h.Title,
        Category = h.Category,
        Description = h.Description,
        Price = h.EstimatedMonthlyCost,
        CoverImageUrl = h.CoverImageUrl,
        IsCourse = h.IsCourse,
        IsWorkshop = h.IsWorkshop,
        IsOffline = h.IsOffline
    };

    private sealed class GeminiResult
    {
        [JsonPropertyName("replyText")]
        public string ReplyText { get; set; } = string.Empty;

        [JsonPropertyName("quickReplies")]
        public List<string>? QuickReplies { get; set; } = [];

        [JsonPropertyName("recommendedHobbyIds")]
        public List<Guid>? RecommendedHobbyIds { get; set; } = [];
    }
}
