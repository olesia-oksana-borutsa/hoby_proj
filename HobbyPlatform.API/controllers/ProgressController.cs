using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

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
            .CountAsync(p => p.UserId == userId && p.IsCompleted);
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
        if (await _context.UserProgresses.AnyAsync(p => p.UserId == userId && p.TaskId == taskId))
            return BadRequest(new { message = "Бали за це завдання вже отримано" });

        var task = await _context.Tasks.FindAsync(taskId);
        if (task == null)
            return NotFound(new { message = "Крок не знайдено" });

        var user = await _context.Users.FindAsync(userId);
        if (user == null)
            return NotFound(new { message = "Користувача не знайдено" });

        var hobby = await _context.Hobbies.FindAsync(task.HobbyId);
        if (hobby == null)
            return NotFound(new { message = "Курс не знайдено" });

        var isAuthor = hobby.AuthorId == userId;
        var isSubscribed = await _context.HobbySubscriptions
            .AnyAsync(s => s.UserId == userId && s.HobbyId == hobby.Id);
        if (!isAuthor && !isSubscribed)
            return BadRequest(new { message = "Для виконання завдань потрібно підписатися на курс" });

        _context.UserProgresses.Add(new UserProgressEntity
        {
            UserId = userId,
            TaskId = taskId,
            IsCompleted = true,
            CompletedAt = DateTime.UtcNow
        });

        user.TotalXp += task.XpReward > 0 ? task.XpReward : 50;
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

        return Ok(new
        {
            completed = true,
            totalXp = user.TotalXp,
            level = user.Level,
            xpReward = task.XpReward > 0 ? task.XpReward : 50
        });
    }
}
