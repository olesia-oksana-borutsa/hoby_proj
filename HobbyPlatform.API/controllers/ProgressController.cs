using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Data;

namespace HobbyPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class ProgressController : ControllerBase
{
    private readonly AppDbContext _context;

    public ProgressController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet("stats/{userId:guid}")]
    public async Task<IActionResult> GetStats(Guid userId)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null)
            return NotFound(new { message = "Користувача не знайдено" });
        var completedTasks = await _context.UserProgresses
            .Where(p => p.UserId == userId && p.IsCompleted)
            .Select(p => p.TaskId)
            .Distinct()
            .CountAsync();
        return Ok(new
        {
            level = user.Level,
            totalXp = user.TotalXp,
            progressToNextLevel = (user.TotalXp % 100) / 100d,
            completedTasks
        });
    }

    [HttpPost("complete-task")]
    public async Task<IActionResult> CompleteTask([FromQuery] Guid userId, [FromQuery] Guid taskId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        var task = await _context.Tasks.FindAsync(taskId);
        if (task == null)
            return NotFound(new { message = "Крок не знайдено" });

        var user = await _context.Users.FindAsync(userId);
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

        if (await _context.UserProgresses.AnyAsync(p => p.UserId == userId && p.TaskId == taskId))
            return BadRequest(new { message = "Бали за це завдання вже отримано" });

        _context.UserProgresses.Add(new UserProgressEntity
        {
            UserId = userId,
            TaskId = taskId,
            IsCompleted = true,
            CompletedAt = DateTime.UtcNow
        });

        user.TotalXp += task.XpReward;
        var newLevel = (user.TotalXp / 100) + 1;
        if (newLevel > user.Level)
        {
            user.Level = newLevel;
            var suffix = Guid.NewGuid().ToString("N")[..4].ToUpperInvariant();
            _context.UserPromoCodes.Add(new UserPromoCodeEntity
            {
                UserId = userId,
                Code = $"LEVEL{newLevel}-{suffix}",
                DiscountPercent = newLevel >= 5 ? 15 : 10,
                IsUsed = false,
                CreatedAt = DateTime.UtcNow,
                ExpiresAt = DateTime.UtcNow.AddDays(30)
            });
        }
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        return Ok(new
        {
            completed = true,
            totalXp = user.TotalXp,
            level = user.Level,
            xpReward = task.XpReward
        });
    }
}
