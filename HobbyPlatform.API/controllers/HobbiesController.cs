using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Dtos.Hobbies;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class HobbiesController : ControllerBase
{
    private readonly AppDbContext _context;

    public HobbiesController(AppDbContext context)
    {
        _context = context;
    }

    // 1. Отримати всі хобі (з можливістю пошуку та фільтрації за категорією/бюджетом)
    [HttpGet]
    public async Task<ActionResult<IEnumerable<HobbyEntity>>> GetHobbies(
        [FromQuery] string? search,
        [FromQuery] string? category,
        [FromQuery] decimal? maxBudget)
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
        return Ok(hobbies);
    }

    [HttpPost]
    public async Task<ActionResult<HobbyEntity>> CreateHobby(CreateOrUpdateHobbyDto dto)
    {
        if (dto.AuthorId == Guid.Empty)
            return BadRequest(new { message = "AuthorId є обов'язковим" });
        if (string.IsNullOrWhiteSpace(dto.Title))
            return BadRequest(new { message = "Назва є обов'язковою" });
        if (await _context.Users.FindAsync(dto.AuthorId) == null)
            return BadRequest(new { message = "Автора не знайдено" });

        var hobby = new HobbyEntity
        {
            AuthorId = dto.AuthorId,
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
            DiscountPercent = Math.Clamp(dto.DiscountPercent, 0, 100)
        };

        AddTasks(hobby, dto.Tasks);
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

        await _context.Tasks
            .Where(t => t.HobbyId == id)
            .ExecuteDeleteAsync();
        hobby.Tasks = new List<TaskEntity>();
        AddTasks(hobby, dto.Tasks);
        await _context.SaveChangesAsync();
        return Ok(hobby);
    }

    [HttpPost("{id:guid}/subscribe")]
    public async Task<IActionResult> Subscribe(Guid id, [FromQuery] Guid userId)
    {
        if (!await _context.Hobbies.AnyAsync(h => h.Id == id))
            return NotFound(new { message = "Хобі не знайдено" });
        if (!await _context.Users.AnyAsync(u => u.Id == userId))
            return BadRequest(new { message = "Користувача не знайдено" });

        var existing = await _context.HobbySubscriptions
            .FirstOrDefaultAsync(s => s.HobbyId == id && s.UserId == userId);
        if (existing != null)
            return Ok(new { subscribed = true });

        _context.HobbySubscriptions.Add(new UserHobbySubscriptionEntity
        {
            HobbyId = id,
            UserId = userId
        });
        await _context.SaveChangesAsync();
        return Ok(new { subscribed = true });
    }

    [HttpGet("{id:guid}/details")]
    public async Task<ActionResult<HobbyDetailsDto>> GetHobbyDetails(Guid id, [FromQuery] Guid userId)
    {
        var hobby = await _context.Hobbies
            .Include(h => h.Tasks.OrderBy(t => t.OrderIndex))
            .FirstOrDefaultAsync(h => h.Id == id);
        if (hobby == null)
            return NotFound(new { message = "Хобі не знайдено" });

        var canViewFullSteps = hobby.AuthorId == userId ||
            await _context.HobbySubscriptions.AnyAsync(s => s.HobbyId == id && s.UserId == userId);
        var totalTaskCount = hobby.Tasks.Count;

        if (!canViewFullSteps)
        {
            hobby.Tasks = hobby.Tasks
                .Take(2)
                .Select(task =>
                {
                task.DetailedInstructions = null;
                task.MediaUrl = null;
                task.MediaType = null;
                    return task;
                })
                .ToList();
        }

        var author = await _context.Users.FindAsync(hobby.AuthorId);
        var ratingQuery = _context.HobbyRatings.Where(r => r.HobbyId == id);
        var averageRating = await ratingQuery.AnyAsync()
            ? await ratingQuery.AverageAsync(r => r.Rating)
            : 0d;
        var completedTaskCount = userId == Guid.Empty
            ? 0
            : await _context.UserProgresses.CountAsync(p =>
                p.UserId == userId && p.IsCompleted &&
                _context.Tasks.Where(t => t.HobbyId == id).Select(t => t.Id).Contains(p.TaskId));

        return Ok(new HobbyDetailsDto
        {
            Hobby = hobby,
            AuthorName = author?.FullName,
            AverageRating = averageRating,
            IsSubscribed = canViewFullSteps,
            IsFavorite = userId != Guid.Empty &&
                await _context.FavoriteHobbies.AnyAsync(f => f.HobbyId == id && f.UserId == userId),
            CompletedTaskCount = completedTaskCount,
            IsCompleted = totalTaskCount > 0 && completedTaskCount >= totalTaskCount
        });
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
        return Ok(hobbies);
    }

    [HttpGet("hot")]
    public async Task<ActionResult<IEnumerable<HobbyEntity>>> GetHotEvents()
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
        return Ok(hobbies);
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
            var taskIds = hobby.Tasks.Select(t => t.Id).ToHashSet();
            var completed = await _context.UserProgresses.CountAsync(p =>
                p.UserId == userId && p.IsCompleted && taskIds.Contains(p.TaskId));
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
        if (await _context.UserProgresses.AnyAsync(p => p.UserId == userId && p.TaskId == taskId))
            return BadRequest(new { message = "Бали за це завдання вже отримано" });

        var task = await _context.Tasks.FindAsync(taskId);
        var user = await _context.Users.FindAsync(userId);
        if (task == null)
            return NotFound(new { message = "Крок не знайдено" });
        if (user == null)
            return NotFound(new { message = "Користувача не знайдено" });

        var hobby = await _context.Hobbies.FindAsync(task.HobbyId);
        if (hobby == null)
            return NotFound(new { message = "Курс не знайдено" });
        var isSubscribed = hobby.AuthorId == userId ||
            await _context.HobbySubscriptions.AnyAsync(s => s.UserId == userId && s.HobbyId == hobby.Id);
        if (!isSubscribed)
            return BadRequest(new { message = "Для виконання завдань потрібно підписатися на курс" });

        var progress = await _context.UserProgresses
            .FirstOrDefaultAsync(p => p.TaskId == taskId && p.UserId == userId);
        if (progress == null)
        {
            progress = new UserProgressEntity
            {
                TaskId = taskId,
                UserId = userId,
                IsCompleted = true,
                CompletedAt = DateTime.UtcNow
            };
            _context.UserProgresses.Add(progress);
            user.TotalXp += task.XpReward > 0 ? task.XpReward : 50;
            user.Level = Math.Max(1, 1 + user.TotalXp / 100);
        }
        else if (!progress.IsCompleted)
        {
            progress.IsCompleted = true;
            progress.CompletedAt = DateTime.UtcNow;
            user.TotalXp += task.XpReward > 0 ? task.XpReward : 50;
            user.Level = Math.Max(1, 1 + user.TotalXp / 100);
        }

        await _context.SaveChangesAsync();
        return Ok(new { completed = true, totalXp = user.TotalXp, level = user.Level });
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
                XpReward = dto.XpReward > 0 ? dto.XpReward : 50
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