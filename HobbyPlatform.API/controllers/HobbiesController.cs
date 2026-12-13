using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Dtos.Hobbies;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;
using System.Globalization;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text.Json.Serialization;

namespace HobbyPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HobbiesController : ControllerBase
{
    private const double DefaultLatitude = 49.8419;
    private const double DefaultLongitude = 24.0315;
    private static readonly SemaphoreSlim NominatimRequestGate = new(1, 1);
    private static DateTime _lastNominatimRequestUtc = DateTime.MinValue;

    private readonly AppDbContext _context;
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IConfiguration _configuration;

    public HobbiesController(
        AppDbContext context,
        IHttpClientFactory httpClientFactory,
        IConfiguration configuration)
    {
        _context = context;
        _httpClientFactory = httpClientFactory;
        _configuration = configuration;
    }

    [HttpGet("map-config")]
    public IActionResult GetMapConfig()
    {
        return Ok(new
        {
            cartoApiKey = _configuration["Map:CartoApiKey"] ?? string.Empty
        });
    }

    // 1. Отримати всі хобі (з можливістю пошуку та фільтрації за категорією/бюджетом)
    [HttpGet]
    public async Task<ActionResult<IEnumerable<HobbyEntity>>> GetHobbies(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] decimal? maxBudget,
        [FromQuery] Guid userId = default)
    {
        var query = _context.Hobbies.Include(h => h.Tasks).AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(h => h.Title.Contains(search) || h.Description.Contains(search));
        }

        if (!string.IsNullOrWhiteSpace(category))
        {
            query = query.Where(h => h.Category == category);
        }

        if (maxBudget.HasValue)
        {
            query = query.Where(h => h.EstimatedMonthlyCost <= maxBudget.Value);
        }

        var hobbies = await query.ToListAsync();
        await PopulateUserHobbyStateAsync(hobbies, userId);
        return Ok(hobbies);
    }

    [HttpPost]
    public async Task<ActionResult<HobbyEntity>> CreateHobby(CreateOrUpdateHobbyDto dto)
    {
        var authorId = dto.AuthorId;
        var authorIdClaim = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (User.Identity?.IsAuthenticated == true)
        {
            if (!Guid.TryParse(authorIdClaim, out authorId) || authorId == Guid.Empty)
                return Unauthorized(new { message = "Не вдалося визначити автора курсу" });
        }
        else if (!string.IsNullOrWhiteSpace(authorIdClaim) &&
                 (!Guid.TryParse(authorIdClaim, out authorId) || authorId == Guid.Empty))
        {
            return BadRequest(new { message = "AuthorId є некоректним" });
        }

        if (authorId == Guid.Empty)
            return BadRequest(new { message = "AuthorId є обов'язковим" });
        if (string.IsNullOrWhiteSpace(dto.Title))
            return BadRequest(new { message = "Назва є обов'язковою" });
        var activityValidationError = ValidateActivity(dto);
        if (activityValidationError is not null)
            return BadRequest(new { message = activityValidationError });
        var xpValidationError = dto.IsCourse ? ValidateTaskXp(dto.Tasks) : null;
        if (xpValidationError is not null)
            return BadRequest(new { message = xpValidationError });
        if (await _context.Users.FindAsync(authorId) == null)
            return BadRequest(new { message = "Автора не знайдено" });

        (double? Latitude, double? Longitude) coordinates;
        try
        {
            coordinates = await ResolveCoordinatesAsync(dto);
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status502BadGateway,
                new { message = "Не вдалося геокодувати адресу. Спробуйте зберегти її пізніше." });
        }
        catch (TaskCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status502BadGateway,
                new { message = "Час очікування геокодування адреси вичерпано." });
        }

        var hobby = new HobbyEntity
        {
            AuthorId = authorId,
            Title = dto.Title.Trim(),
            Description = dto.Description?.Trim() ?? string.Empty,
            Category = dto.Category?.Trim() ?? string.Empty,
            Difficulty = dto.Difficulty ?? "Beginner",
            EstimatedMonthlyCost = dto.EstimatedMonthlyCost,
            Format = dto.Format ?? "Both",
            ActivityType = dto.ActivityType ?? "Calm",
            CoverImageUrl = dto.CoverImageUrl,
            ImageUrl = dto.CoverImageUrl,
            IsCourse = dto.IsCourse,
            IsWorkshop = dto.IsWorkshop,
            StartDate = dto.StartDate,
            DiscountPercent = Math.Clamp(dto.DiscountPercent, 0, 100),
            IsOffline = dto.IsOffline,
            LocationAddress = string.IsNullOrWhiteSpace(dto.LocationAddress)
                ? null
                : dto.LocationAddress.Trim(),
            Latitude = coordinates.Latitude,
            Longitude = coordinates.Longitude
        };

        AddTasks(hobby, dto.IsCourse ? dto.Tasks ?? [] : []);
        _context.Hobbies.Add(hobby);
        await _context.SaveChangesAsync();
        return CreatedAtAction(nameof(GetHobbyById), new { id = hobby.Id }, hobby);
    }

    [HttpPut("{id:guid}")]
    public async Task<ActionResult<HobbyEntity>> UpdateHobby(Guid id, CreateOrUpdateHobbyDto dto)
    {
        var hobby = await _context.Hobbies.Include(h => h.Tasks).FirstOrDefaultAsync(h => h.Id == id);
        if (hobby == null)
            return NotFound(new { message = "Хобі не знайдено" });
        if (hobby.AuthorId != dto.AuthorId)
            return Forbid();
        var activityValidationError = ValidateActivity(dto);
        if (activityValidationError is not null)
            return BadRequest(new { message = activityValidationError });
        var xpValidationError = dto.IsCourse ? ValidateTaskXp(dto.Tasks) : null;
        if (xpValidationError is not null)
            return BadRequest(new { message = xpValidationError });

        (double? Latitude, double? Longitude) coordinates;
        try
        {
            coordinates = await ResolveCoordinatesAsync(dto);
        }
        catch (HttpRequestException)
        {
            return StatusCode(StatusCodes.Status502BadGateway,
                new { message = "Не вдалося геокодувати адресу. Спробуйте зберегти її пізніше." });
        }
        catch (TaskCanceledException) when (!HttpContext.RequestAborted.IsCancellationRequested)
        {
            return StatusCode(StatusCodes.Status502BadGateway,
                new { message = "Час очікування геокодування адреси вичерпано." });
        }

        hobby.Title = dto.Title.Trim();
        hobby.Description = dto.Description?.Trim() ?? string.Empty;
        hobby.Category = dto.Category?.Trim() ?? string.Empty;
        hobby.Difficulty = dto.Difficulty ?? "Beginner";
        hobby.EstimatedMonthlyCost = dto.EstimatedMonthlyCost;
        hobby.Format = dto.Format ?? "Both";
        hobby.ActivityType = dto.ActivityType ?? "Calm";
        hobby.CoverImageUrl = dto.CoverImageUrl;
        hobby.ImageUrl = dto.CoverImageUrl;
        hobby.IsCourse = dto.IsCourse;
        hobby.IsWorkshop = dto.IsWorkshop;
        hobby.StartDate = dto.StartDate;
        hobby.DiscountPercent = Math.Clamp(dto.DiscountPercent, 0, 100);
        hobby.IsOffline = dto.IsOffline;
        hobby.LocationAddress = string.IsNullOrWhiteSpace(dto.LocationAddress)
            ? null
            : dto.LocationAddress.Trim();
        hobby.Latitude = coordinates.Latitude;
        hobby.Longitude = coordinates.Longitude;

        _context.Tasks.RemoveRange(hobby.Tasks);
        hobby.Tasks.Clear();
        AddTasks(hobby, dto.IsCourse ? dto.Tasks ?? [] : []);
        foreach (var task in hobby.Tasks)
            _context.Tasks.Add(task);
        await _context.SaveChangesAsync();
        return Ok(hobby);
    }

    [HttpPost("{id:guid}/subscribe")]
    public async Task<IActionResult> Subscribe(
        Guid id,
        [FromQuery] Guid userId,
        [FromQuery] string? promoCode = null)
    {
        var hobby = await _context.Hobbies.FirstOrDefaultAsync(h => h.Id == id);
        if (hobby is null)
            return NotFound(new { message = "Хобі не знайдено" });
        if (!await _context.Users.AnyAsync(u => u.Id == userId))
            return BadRequest(new { message = "Користувача не знайдено" });

        if (!string.IsNullOrWhiteSpace(promoCode) && hobby.EstimatedMonthlyCost <= 0)
            return BadRequest(new { message = "Для безкоштовного курсу промокод не потрібен" });

        await using var transaction =
            await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var existing = await _context.HobbySubscriptions
            .FirstOrDefaultAsync(s => s.HobbyId == id && s.UserId == userId);
        if (existing != null)
            return Ok(new { subscribed = true });

        UserPromoCodeEntity? promo = null;
        if (!string.IsNullOrWhiteSpace(promoCode))
        {
            var normalizedCode = promoCode.Trim().ToUpperInvariant();
            var now = DateTime.UtcNow;
            promo = await _context.UserPromoCodes.FirstOrDefaultAsync(p =>
                p.UserId == userId &&
                p.Code == normalizedCode &&
                !p.IsUsed &&
                (p.ExpiresAt == null || p.ExpiresAt > now));
            if (promo is null)
                return BadRequest(new { message = "Промокод недійсний або вже використаний" });
        }

        _context.HobbySubscriptions.Add(new UserHobbySubscriptionEntity
        {
            HobbyId = id,
            UserId = userId
        });
        if (promo is not null)
            promo.IsUsed = true;
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(new { subscribed = true });
    }

    [HttpGet("{id:guid}/details")]
    public async Task<ActionResult<HobbyDetailsDto>> GetHobbyDetails(Guid id, [FromQuery] Guid userId)
    {
        var hobby = await _context.Hobbies
            .Include(h => h.Tasks)
            .FirstOrDefaultAsync(h => h.Id == id);
        if (hobby == null)
            return NotFound(new { message = "Хобі не знайдено" });

        hobby.Tasks = hobby.Tasks.OrderBy(task => task.OrderIndex).ToList();
        var isAuthor = userId != Guid.Empty && hobby.AuthorId == userId;
        var isSubscribed = userId != Guid.Empty &&
            await _context.HobbySubscriptions.AnyAsync(s => s.HobbyId == id && s.UserId == userId);
        var canViewFullSteps = isAuthor || isSubscribed;
        var totalTaskCount = hobby.Tasks.Count;
        List<Guid> completedTaskIds = [];
        if (userId != Guid.Empty)
        {
            var userProgressTaskIds = await _context.UserProgresses
                .Where(progress => progress.UserId == userId && progress.IsCompleted)
                .Select(progress => progress.TaskId)
                .ToListAsync();
            var hobbyTaskIds = hobby.Tasks.Select(task => task.Id).ToHashSet();
            completedTaskIds = userProgressTaskIds
                .Where(taskId => hobbyTaskIds.Contains(taskId))
                .Distinct()
                .ToList();
        }

        foreach (var task in hobby.Tasks)
            task.IsCompleted = completedTaskIds.Contains(task.Id);

        if (!canViewFullSteps)
        {
            foreach (var task in hobby.Tasks)
            {
                task.DetailedInstructions = null;
                task.MediaUrl = null;
                task.MediaType = null;
            }
        }

        var author = await _context.Users.FindAsync(hobby.AuthorId);
        var ratingQuery = _context.HobbyRatings.Where(r => r.HobbyId == id);
        var averageRating = await ratingQuery.AnyAsync()
            ? await ratingQuery.AverageAsync(r => r.Rating)
            : 0d;
        var completedTaskCount = completedTaskIds.Count;

        return Ok(new HobbyDetailsDto
        {
            Hobby = hobby,
            IsOffline = hobby.IsOffline,
            LocationAddress = hobby.LocationAddress,
            Latitude = hobby.Latitude,
            Longitude = hobby.Longitude,
            AuthorName = author?.FullName,
            AverageRating = averageRating,
            IsSubscribed = isSubscribed,
            CanViewFullSteps = canViewFullSteps,
            IsFavorite = userId != Guid.Empty &&
                await _context.FavoriteHobbies.AnyAsync(f => f.HobbyId == id && f.UserId == userId),
            CompletedTaskCount = completedTaskCount,
            TotalTaskCount = totalTaskCount,
            IsCompleted = totalTaskCount > 0 && completedTaskCount >= totalTaskCount
        });
    }

    [HttpGet("{id:guid}/locations")]
    public async Task<ActionResult<IEnumerable<HobbyLocationDto>>> GetLocations(Guid id)
    {
        var hobby = await _context.Hobbies.FirstOrDefaultAsync(item => item.Id == id);
        if (hobby is null)
            return NotFound(new { message = "Хобі не знайдено" });

        var locations = new List<HobbyLocationDto>();
        if (hobby.IsOffline &&
            !string.IsNullOrWhiteSpace(hobby.LocationAddress) &&
            hobby.Latitude.HasValue &&
            hobby.Longitude.HasValue)
        {
            locations.Add(new HobbyLocationDto
            {
                Id = Guid.NewGuid(),
                HobbyId = hobby.Id,
                Title = $"{hobby.Title} — студія автора",
                Address = hobby.LocationAddress,
                Latitude = hobby.Latitude.Value,
                Longitude = hobby.Longitude.Value,
                ScheduleInfo = hobby.StartDate.HasValue
                    ? $"Старт: {hobby.StartDate.Value.ToLocalTime():dd.MM.yyyy HH:mm}"
                    : "Графік уточнюйте в автора",
                IsPrimaryAuthorLocation = true
            });
        }

        var category = string.IsNullOrWhiteSpace(hobby.Category)
            ? "творчості"
            : hobby.Category.Trim();
        locations.AddRange(
        [
            new HobbyLocationDto
            {
                Id = Guid.NewGuid(),
                HobbyId = hobby.Id,
                Title = $"{category}: Центр творчості на пл. Ринок",
                Address = "Львів, пл. Ринок, 10",
                Latitude = 49.8419,
                Longitude = 24.0315,
                ScheduleInfo = "За попереднім записом"
            },
            new HobbyLocationDto
            {
                Id = Guid.NewGuid(),
                HobbyId = hobby.Id,
                Title = $"{category}: Арт-простір біля Стрийського парку",
                Address = "Львів, вул. Уласа Самчука, 2",
                Latitude = 49.8268,
                Longitude = 24.0279,
                ScheduleInfo = "Графік уточнюйте у студії"
            },
            new HobbyLocationDto
            {
                Id = Guid.NewGuid(),
                HobbyId = hobby.Id,
                Title = $"{category}: Майстерня на вул. Вірменській",
                Address = "Львів, вул. Вірменська, 15",
                Latitude = 49.8432,
                Longitude = 24.0328,
                ScheduleInfo = "За попереднім записом"
            }
        ]);

        return Ok(locations);
    }

    [HttpGet("craft-places")]
    public async Task<ActionResult<IEnumerable<CraftPlaceDto>>> GetCraftPlaces()
    {
        var offlineHobbies = await _context.Hobbies
            .Where(hobby => hobby.IsOffline &&
                            hobby.Latitude.HasValue &&
                            hobby.Longitude.HasValue)
            .OrderBy(hobby => hobby.StartDate)
            .ToListAsync();

        var places = offlineHobbies.Select(hobby => new CraftPlaceDto
        {
            Id = hobby.Id,
            HobbyId = hobby.Id,
            Title = hobby.Title,
            Type = "Майстер-клас",
            Address = hobby.LocationAddress ?? "Адресу уточнюйте в автора",
            Description = hobby.Description,
            Latitude = hobby.Latitude!.Value,
            Longitude = hobby.Longitude!.Value,
            ScheduleInfo = hobby.StartDate.HasValue
                ? $"Старт: {hobby.StartDate.Value.ToLocalTime():dd.MM.yyyy HH:mm}"
                : "Графік уточнюйте в автора"
        }).ToList();

        places.AddRange(
        [
            new CraftPlaceDto
            {
                Id = Guid.NewGuid(),
                Title = "Писанкарство та вишивка",
                Type = "Крафтова крамниця",
                Address = "Львів, пл. Ринок, 10",
                Description = "Заготовки для писанок, фарби, нитки, п'яльця та матеріали для традиційної вишивки.",
                Latitude = 49.8419,
                Longitude = 24.0315,
                ScheduleInfo = "Графік уточнюйте перед візитом"
            },
            new CraftPlaceDto
            {
                Id = Guid.NewGuid(),
                Title = "Матеріали для ручної вишивки",
                Type = "Крафтова крамниця",
                Address = "Львів, вул. Вірменська, 15",
                Description = "Добірка полотна, муліне, голок та наборів для вишивки й текстильного декору.",
                Latitude = 49.8432,
                Longitude = 24.0328,
                ScheduleInfo = "Графік уточнюйте перед візитом"
            },
            new CraftPlaceDto
            {
                Id = Guid.NewGuid(),
                Title = "Гончарна майстерня",
                Type = "Творча студія",
                Address = "Львів, біля Стрийського парку",
                Description = "Кераміка ручної роботи, глина та простір для знайомства з гончарством.",
                Latitude = 49.8268,
                Longitude = 24.0279,
                ScheduleInfo = "Відвідування за попереднім записом"
            },
            new CraftPlaceDto
            {
                Id = Guid.NewGuid(),
                Title = "Арт-лавка локальних майстрів",
                Type = "Крафтова крамниця",
                Address = "Львів, центр міста",
                Description = "Хендмейд-подарунки, авторські прикраси та вироби місцевих ремісників.",
                Latitude = 49.8407,
                Longitude = 24.0299,
                ScheduleInfo = "Графік уточнюйте перед візитом"
            },
            new CraftPlaceDto
            {
                Id = Guid.NewGuid(),
                Title = "Арт-студія декоративного мистецтва",
                Type = "Творча студія",
                Address = "Львів, неподалік площі Ринок",
                Description = "Заняття з декору, живопису та знайомство з матеріалами для творчих проєктів.",
                Latitude = 49.8427,
                Longitude = 24.0341,
                ScheduleInfo = "Заняття за попереднім записом"
            }
        ]);

        return Ok(places);
    }

    private async Task<(double? Latitude, double? Longitude)> ResolveCoordinatesAsync(
        CreateOrUpdateHobbyDto dto)
    {
        if (!dto.IsOffline || string.IsNullOrWhiteSpace(dto.LocationAddress) ||
            (dto.Latitude.HasValue && dto.Longitude.HasValue))
            return (dto.Latitude, dto.Longitude);

        await NominatimRequestGate.WaitAsync(HttpContext.RequestAborted);
        try
        {
            var wait = TimeSpan.FromSeconds(1) -
                (DateTime.UtcNow - _lastNominatimRequestUtc);
            if (wait > TimeSpan.Zero)
                await Task.Delay(wait, HttpContext.RequestAborted);
            _lastNominatimRequestUtc = DateTime.UtcNow;

            var client = _httpClientFactory.CreateClient("Nominatim");
            var address = Uri.EscapeDataString(dto.LocationAddress.Trim());
            using var request = new HttpRequestMessage(
                HttpMethod.Get,
                $"https://nominatim.openstreetmap.org/search?q={address}&format=json&limit=1");
            request.Headers.UserAgent.ParseAdd("HobbyPlatformApp/1.0");

            using var response = await client.SendAsync(request, HttpContext.RequestAborted);
            response.EnsureSuccessStatusCode();
            var results = await response.Content.ReadFromJsonAsync<List<NominatimSearchResult>>(
                cancellationToken: HttpContext.RequestAborted);
            var result = results?.FirstOrDefault();
            if (result is not null &&
                double.TryParse(result.Latitude, CultureInfo.InvariantCulture, out var latitude) &&
                double.TryParse(result.Longitude, CultureInfo.InvariantCulture, out var longitude) &&
                latitude is >= -90 and <= 90 &&
                longitude is >= -180 and <= 180)
                return (latitude, longitude);

            return (DefaultLatitude, DefaultLongitude);
        }
        finally
        {
            NominatimRequestGate.Release();
        }
    }

    private sealed class NominatimSearchResult
    {
        [JsonPropertyName("lat")]
        public string? Latitude { get; set; }

        [JsonPropertyName("lon")]
        public string? Longitude { get; set; }
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<IActionResult> AddComment(Guid id, HobbyCommentDto dto)
    {
        if (!await _context.Hobbies.AnyAsync(h => h.Id == id))
            return NotFound(new { message = "Хобі не знайдено" });
        if (string.IsNullOrWhiteSpace(dto.Text))
            return BadRequest(new { message = "Текст коментаря є обов'язковим" });

        var user = await _context.Users.FindAsync(dto.UserId);
        if (user == null)
            return BadRequest(new { message = "Користувача не знайдено" });

        var comment = new HobbyCommentEntity
        {
            HobbyId = id,
            UserId = dto.UserId,
            AuthorName = string.IsNullOrWhiteSpace(dto.AuthorName) ? user.FullName : dto.AuthorName.Trim(),
            Text = dto.Text.Trim(),
            IsQuestionToAuthor = dto.IsQuestionToAuthor,
            MediaUrl = dto.MediaUrl,
            MediaType = dto.MediaType,
            IsFinalReport = dto.IsFinalReport,
            ParentCommentId = dto.ParentCommentId
        };
        _context.HobbyComments.Add(comment);
        await _context.SaveChangesAsync();
        return Ok(comment);
    }

    [HttpGet("{id:guid}/comments")]
    public async Task<ActionResult<IEnumerable<HobbyCommentEntity>>> GetComments(
        Guid id, [FromQuery] Guid userId)
    {
        var all = await _context.HobbyComments
            .Where(c => c.HobbyId == id)
            .OrderByDescending(c => c.CreatedAt)
            .ToListAsync();
        var commenterIds = all.Select(c => c.UserId).Distinct().ToList();
        var avatars = await _context.Users
            .Where(user => commenterIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id, user => user.AvatarUrl);
        foreach (var comment in all)
            comment.AvatarUrl = avatars.GetValueOrDefault(comment.UserId);

        var top = all.Where(c => c.ParentCommentId == null).ToList();
        var hobby = await _context.Hobbies.FindAsync(id);
        foreach (var comment in top)
        {
            comment.Replies = all.Where(r => r.ParentCommentId == comment.Id)
                .OrderBy(r => r.CreatedAt).ToList();
            comment.CanEdit = comment.UserId == userId;
            comment.CanReply = userId != Guid.Empty &&
                (!comment.IsQuestionToAuthor || hobby?.AuthorId == userId);
            foreach (var reply in comment.Replies)
            {
                reply.CanEdit = reply.UserId == userId;
                reply.CanReply = false;
            }
        }
        return Ok(top);
    }

    [HttpPost("{id:guid}/comments/{parentId:guid}/replies")]
    public async Task<IActionResult> ReplyToComment(Guid id, Guid parentId, ReplyCommentDto dto)
    {
        var parent = await _context.HobbyComments
            .FirstOrDefaultAsync(c => c.Id == parentId && c.HobbyId == id);
        if (parent == null)
            return NotFound(new { message = "Коментар не знайдено" });

        var hobby = await _context.Hobbies.FindAsync(id);
        if (hobby == null)
            return NotFound(new { message = "Курс не знайдено" });
        if (parent.IsQuestionToAuthor && hobby.AuthorId != dto.UserId)
            return StatusCode(StatusCodes.Status403Forbidden,
                new { message = "Відповідати на питання автора може лише автор курсу" });

        var user = await _context.Users.FindAsync(dto.UserId);
        if (user == null)
            return BadRequest(new { message = "Користувача не знайдено" });
        if (string.IsNullOrWhiteSpace(dto.Text))
            return BadRequest(new { message = "Текст відповіді є обов'язковим" });

        var reply = new HobbyCommentEntity
        {
            HobbyId = id,
            UserId = dto.UserId,
            AuthorName = string.IsNullOrWhiteSpace(dto.AuthorName) ? user.FullName : dto.AuthorName.Trim(),
            Text = dto.Text.Trim(),
            IsQuestionToAuthor = parent.IsQuestionToAuthor,
            ParentCommentId = parentId
        };
        _context.HobbyComments.Add(reply);
        await _context.SaveChangesAsync();
        return Ok(reply);
    }

    [HttpPut("comments/{commentId:guid}")]
    public async Task<IActionResult> UpdateComment(Guid commentId, UpdateCommentDto dto)
    {
        var comment = await _context.HobbyComments.FindAsync(commentId);
        if (comment == null)
            return NotFound(new { message = "Коментар не знайдено" });
        if (comment.UserId != dto.UserId)
            return StatusCode(StatusCodes.Status403Forbidden,
                new { message = "Редагувати можна лише власний коментар" });
        if (string.IsNullOrWhiteSpace(dto.Text))
            return BadRequest(new { message = "Текст коментаря є обов'язковим" });

        comment.Text = dto.Text.Trim();
        comment.IsQuestionToAuthor = dto.IsQuestionToAuthor;
        comment.MediaUrl = dto.MediaUrl;
        comment.MediaType = dto.MediaType;
        await _context.SaveChangesAsync();
        return Ok(comment);
    }

    [HttpPost("{id:guid}/favorite")]
    public async Task<IActionResult> ToggleFavorite(Guid id, [FromQuery] Guid userId)
    {
        if (!await _context.Hobbies.AnyAsync(h => h.Id == id))
            return NotFound(new { message = "Хобі не знайдено" });
        var favorite = await _context.FavoriteHobbies
            .FirstOrDefaultAsync(f => f.HobbyId == id && f.UserId == userId);
        if (favorite != null)
        {
            _context.FavoriteHobbies.Remove(favorite);
            await _context.SaveChangesAsync();
            return Ok(new { isFavorite = false });
        }
        _context.FavoriteHobbies.Add(new UserFavoriteHobbyEntity { HobbyId = id, UserId = userId });
        await _context.SaveChangesAsync();
        return Ok(new { isFavorite = true });
    }

    [HttpGet("favorites/{userId:guid}")]
    public async Task<ActionResult<IEnumerable<HobbyEntity>>> GetFavoriteHobbies(Guid userId)
    {
        var ids = await _context.FavoriteHobbies
            .Where(f => f.UserId == userId)
            .Select(f => f.HobbyId)
            .ToListAsync();
        var hobbies = await _context.Hobbies.Include(h => h.Tasks)
            .Where(h => ids.Contains(h.Id)).ToListAsync();
        return Ok(hobbies);
    }

    [HttpGet("created/{userId:guid}")]
    public async Task<ActionResult<IEnumerable<HobbyEntity>>> GetCreatedHobbies(Guid userId)
    {
        var hobbies = await _context.Hobbies.Include(h => h.Tasks)
            .Where(h => h.AuthorId == userId)
            .ToListAsync();
        foreach (var hobby in hobbies)
        {
            if (!hobby.IsCourse && !hobby.IsWorkshop && hobby.StartDate.HasValue)
            {
                hobby.IsWorkshop = true;
            }
        }
        return Ok(hobbies);
    }

    [HttpGet("hot")]
    public async Task<ActionResult<IEnumerable<HobbyEntity>>> GetHotEvents(
        [FromQuery] Guid userId = default)
    {
        var now = DateTime.UtcNow;
        var soon = now.AddHours(72);
        var hobbies = await _context.Hobbies
            .Include(h => h.Tasks)
            .Where(h =>
                h.DiscountPercent > 0 ||
                (h.StartDate != null && h.StartDate > now && h.StartDate <= soon))
            .OrderBy(h => h.StartDate)
            .ToListAsync();
        await PopulateUserHobbyStateAsync(hobbies, userId);
        return Ok(hobbies);
    }

    private async Task PopulateUserHobbyStateAsync(
        List<HobbyEntity> hobbies,
        Guid userId)
    {
        if (userId == Guid.Empty || hobbies.Count == 0)
            return;

        var hobbyIds = hobbies.Select(hobby => hobby.Id).ToList();
        var favoriteIds = await _context.FavoriteHobbies
            .Where(favorite => favorite.UserId == userId && hobbyIds.Contains(favorite.HobbyId))
            .Select(favorite => favorite.HobbyId)
            .ToListAsync();
        var subscribedIds = await _context.HobbySubscriptions
            .Where(subscription => subscription.UserId == userId &&
                                   hobbyIds.Contains(subscription.HobbyId))
            .Select(subscription => subscription.HobbyId)
            .ToListAsync();
        var subscribedTaskIds = hobbies
            .Where(hobby => subscribedIds.Contains(hobby.Id))
            .SelectMany(hobby => hobby.Tasks.Select(task => task.Id))
            .ToList();
        var completedTaskIds = new List<Guid>();
        if (subscribedTaskIds.Count > 0)
        {
            completedTaskIds = await _context.UserProgresses
                .Where(progress => progress.UserId == userId &&
                                   progress.IsCompleted &&
                                   subscribedTaskIds.Contains(progress.TaskId))
                .Select(progress => progress.TaskId)
                .ToListAsync();
        }

        foreach (var hobby in hobbies)
        {
            hobby.IsFavorite = favoriteIds.Contains(hobby.Id);
            hobby.IsSubscribed = subscribedIds.Contains(hobby.Id);
            var total = hobby.Tasks.Count;
            var completed = hobby.Tasks.Count(task => completedTaskIds.Contains(task.Id));
            hobby.ProgressPercent = total == 0 ? 0 : (int)Math.Round(completed * 100d / total);
        }
    }

    [HttpGet("subscribed/{userId:guid}")]
    public async Task<ActionResult<IEnumerable<SubscribedHobbyDto>>> GetSubscribedHobbies(Guid userId)
    {
        var ids = await _context.HobbySubscriptions
            .Where(s => s.UserId == userId)
            .Select(s => s.HobbyId)
            .ToListAsync();
        var hobbies = await _context.Hobbies.Include(h => h.Tasks)
            .Where(h => ids.Contains(h.Id))
            .ToListAsync();
        var result = new List<SubscribedHobbyDto>();
        foreach (var hobby in hobbies)
        {
            var author = await _context.Users.FindAsync(hobby.AuthorId);
            var total = hobby.Tasks.Count;
            var taskIds = hobby.Tasks.Select(task => task.Id).ToHashSet();
            var userProgressTaskIds = await _context.UserProgresses
                .Where(progress => progress.UserId == userId && progress.IsCompleted)
                .Select(progress => progress.TaskId)
                .ToListAsync();
            var completed = userProgressTaskIds.Count(taskIds.Contains);
            result.Add(new SubscribedHobbyDto
            {
                Hobby = hobby,
                AuthorName = author?.FullName,
                CompletedTaskCount = completed,
                TotalTaskCount = total,
                ProgressPercent = total == 0 ? 0 : (int)Math.Round(completed * 100d / total)
            });
        }
        return Ok(result);
    }

    [HttpPost("{id:guid}/rating")]
    public async Task<IActionResult> RateHobby(Guid id, HobbyRatingDto dto)
    {
        if (dto.Rating is < 1 or > 5)
            return BadRequest(new { message = "Оцінка має бути від 1 до 5" });
        if (!await _context.Hobbies.AnyAsync(h => h.Id == id))
            return NotFound(new { message = "Хобі не знайдено" });

        var rating = await _context.HobbyRatings
            .FirstOrDefaultAsync(r => r.HobbyId == id && r.UserId == dto.UserId);
        if (rating == null)
        {
            _context.HobbyRatings.Add(new HobbyRatingEntity
            {
                HobbyId = id,
                UserId = dto.UserId,
                Rating = dto.Rating
            });
        }
        else
        {
            rating.Rating = dto.Rating;
            rating.UpdatedAt = DateTime.UtcNow;
        }
        await _context.SaveChangesAsync();
        var average = await _context.HobbyRatings.Where(r => r.HobbyId == id).AverageAsync(r => r.Rating);
        return Ok(new { averageRating = average });
    }

    [HttpPost("tasks/{taskId:guid}/complete")]
    public async Task<IActionResult> CompleteTask(Guid taskId, [FromQuery] Guid userId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(
            System.Data.IsolationLevel.Serializable);

        var task = await _context.Tasks.FindAsync(taskId);
        var user = await _context.Users.FindAsync(userId);
        if (task == null)
            return NotFound(new { message = "Крок не знайдено" });
        if (user == null)
            return NotFound(new { message = "Користувача не знайдено" });

        var hobby = await _context.Hobbies.FindAsync(task.HobbyId);
        if (hobby == null)
            return NotFound(new { message = "Курс не знайдено" });
        if (hobby.AuthorId == userId)
            return BadRequest(new { message = "Автор не може отримувати XP за власний курс" });

        var isSubscribed = await _context.HobbySubscriptions
            .AnyAsync(s => s.UserId == userId && s.HobbyId == hobby.Id);
        if (!isSubscribed)
            return BadRequest(new { message = "Для виконання завдань потрібно підписатися на курс" });
        if (task.XpReward is < 5 or > 50)
            return BadRequest(new { message = "XP за крок має бути в межах від 5 до 50" });
        var totalCourseXp = await _context.Tasks
            .Where(courseTask => courseTask.HobbyId == hobby.Id)
            .SumAsync(courseTask => (long)courseTask.XpReward);
        if (totalCourseXp > 100)
            return BadRequest(new { message = "Загальна кількість балів за курс не може перевищувати 100 XP" });

        if (await _context.UserProgresses.AnyAsync(p => p.TaskId == taskId && p.UserId == userId))
            return BadRequest(new { message = "Бали за це завдання вже отримано" });

        _context.UserProgresses.Add(new UserProgressEntity
        {
            TaskId = taskId,
            UserId = userId,
            IsCompleted = true,
            CompletedAt = DateTime.UtcNow
        });
        user.TotalXp += task.XpReward;
        user.Level = Math.Max(1, 1 + user.TotalXp / 100);

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();
        return Ok(new { completed = true, totalXp = user.TotalXp, level = user.Level });
    }

    private static string? ValidateTaskXp(IEnumerable<HobbyTaskDto>? tasks)
    {
        var rewards = tasks?
            .Where(task => !string.IsNullOrWhiteSpace(task.Title))
            .Select(task => task.XpReward)
            .ToList() ?? [];

        if (rewards.Any(reward => reward < 5))
            return "Мінімум 5 XP за один крок";
        if (rewards.Any(reward => reward > 50))
            return "Максимум 50 XP за один крок";
        if (rewards.Sum(reward => (long)reward) > 100)
            return "Загальна кількість балів за курс не може перевищувати 100 XP";
        return null;
    }

    private static string? ValidateActivity(CreateOrUpdateHobbyDto dto)
    {
        if (dto.IsCourse == dto.IsWorkshop)
            return "Оберіть рівно один тип активності: курс або майстер-клас.";
        if (dto.IsWorkshop && dto.StartDate is null)
            return "Для майстер-класу вкажіть дату й час проведення.";
        if (dto.IsWorkshop && dto.IsOffline && string.IsNullOrWhiteSpace(dto.LocationAddress))
            return "Для офлайн-майстер-класу вкажіть адресу проведення.";
        return null;
    }

    private static void AddTasks(HobbyEntity hobby, IEnumerable<HobbyTaskDto> tasks)
    {
        var index = 0;
        foreach (var dto in tasks.Where(t => !string.IsNullOrWhiteSpace(t.Title)))
        {
            hobby.Tasks.Add(new TaskEntity
            {
                HobbyId = hobby.Id,
                Title = dto.Title.Trim(),
                Description = dto.Description?.Trim() ?? string.Empty,
                DetailedInstructions = dto.DetailedInstructions?.Trim(),
                MediaUrl = dto.MediaUrl,
                MediaType = dto.MediaType is "Video" or "Image" ? dto.MediaType : null,
                OrderIndex = dto.OrderIndex > 0 ? dto.OrderIndex : index,
                XpReward = dto.XpReward
            });
            index++;
        }
    }

    // 2. Отримати одне конкретне хобі за його ID (з усіма завданнями/челенджами)
    [HttpGet("{id:guid}")]
    public async Task<ActionResult<HobbyDetailsDto>> GetHobbyById(
        Guid id, [FromQuery] Guid userId)
    {
        return await GetHobbyDetails(id, userId);
    }
}