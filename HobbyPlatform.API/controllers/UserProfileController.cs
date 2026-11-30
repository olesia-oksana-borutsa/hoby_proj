using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Dtos.Community;
using HobbyPlatform.Shared.Dtos.User;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class UserProfileController : ControllerBase
{
    private readonly AppDbContext _context;

    public UserProfileController(AppDbContext context)
    {
        _context = context;
    }

    // Збереження або оновлення відповідей Onboarding-опитування
    [HttpPost("onboarding")]
    public async Task<IActionResult> SaveOnboarding([FromBody] SaveOnboardingDto dto)
    {
        var user = await _context.Users.FindAsync(dto.UserId);
        if (user == null)
        {
            return NotFound(new { message = "Користувача не знайдено" });
        }

        var onboarding = await _context.UserOnboardings.FirstOrDefaultAsync(o => o.UserId == dto.UserId);

        if (onboarding == null)
        {
            onboarding = new UserOnboardingEntity { UserId = dto.UserId };
            _context.UserOnboardings.Add(onboarding);
        }

        onboarding.FreeHoursPerWeek = dto.FreeHoursPerWeek;
        onboarding.MonthlyBudget = dto.MonthlyBudget;
        onboarding.PreferredActivityType = dto.PreferredActivityType;
        onboarding.PreferredFormat = dto.PreferredFormat;

        await _context.SaveChangesAsync();
        return Ok(new { message = "Опитування успішно збережено!" });
    }

    [HttpPut("{userId:guid}")]
    public async Task<ActionResult<UserEntity>> UpdateProfile(Guid userId, [FromBody] UpdateProfileDto dto)
    {
        var fullName = dto.FullName?.Trim() ?? string.Empty;
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return BadRequest(new { message = "Ім'я не може бути порожнім" });
        }

        var user = await _context.Users
            .Include(u => u.Onboarding)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            return NotFound(new { message = "Профіль не знайдено" });
        }

        user.FullName = fullName;
        user.PhoneNumber = EmptyToNull(dto.PhoneNumber);
        user.Occupation = EmptyToNull(dto.Occupation);
        user.Experience = EmptyToNull(dto.Experience);
        user.Bio = EmptyToNull(dto.Bio);
        user.AvatarUrl = EmptyToNull(dto.AvatarUrl);
        await _context.SaveChangesAsync();
        return Ok(user);
    }

    // Отримання профілю користувача за ID
    [HttpGet("{userId:guid}")]
    public async Task<ActionResult<UserEntity>> GetProfile(Guid userId)
    {
        var user = await _context.Users
            .Include(u => u.Onboarding)
            .Include(u => u.Progresses)
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (user == null)
        {
            return NotFound(new { message = "Профіль не знайдено" });
        }

        return Ok(user);
    }

    [HttpGet("{userId:guid}/public")]
    public async Task<ActionResult<UserPublicProfileDto>> GetPublicProfile(Guid userId)
    {
        var user = await _context.Users.FindAsync(userId);
        if (user == null)
            return NotFound(new { message = "Профіль не знайдено" });

        var hobbies = await _context.Hobbies
            .Where(hobby => hobby.AuthorId == userId)
            .OrderByDescending(hobby => hobby.Id)
            .ToListAsync();
        var projects = await _context.UserProjects
            .Where(project => project.UserId == userId)
            .OrderByDescending(project => project.CreatedAt)
            .ToListAsync();
        var projectIds = projects.Select(project => project.Id).ToList();
        var comments = await _context.ProjectComments
            .Where(comment => projectIds.Contains(comment.ProjectId))
            .OrderBy(comment => comment.CreatedAt)
            .ToListAsync();
        var likes = await _context.ProjectLikes
            .Where(like => projectIds.Contains(like.ProjectId))
            .ToListAsync();
        var commenterIds = comments.Select(comment => comment.UserId).Distinct().ToList();
        var commentAuthors = await _context.Users
            .Where(author => commenterIds.Contains(author.Id))
            .ToDictionaryAsync(author => author.Id);

        var posts = projects.Select(project => new CommunityPostDto
        {
            Id = project.Id,
            UserId = project.UserId,
            HobbyId = project.HobbyId,
            Title = project.Title,
            Description = project.Description,
            MediaUrl = project.MediaUrl,
            MediaType = project.MediaType,
            CreatedAt = project.CreatedAt,
            AuthorName = user.FullName,
            AuthorAvatarUrl = user.AvatarUrl,
            LikeCount = likes.Count(like => like.ProjectId == project.Id),
            Comments = comments
                .Where(comment => comment.ProjectId == project.Id)
                .Select(comment =>
                {
                    commentAuthors.TryGetValue(comment.UserId, out var commentAuthor);
                    return new CommunityCommentDto
                    {
                        Id = comment.Id,
                        ProjectId = comment.ProjectId,
                        UserId = comment.UserId,
                        AuthorName = comment.AuthorName,
                        AuthorAvatarUrl = commentAuthor?.AvatarUrl,
                        Text = comment.Text,
                        CreatedAt = comment.CreatedAt
                    };
                })
                .ToList()
        }).ToList();

        return Ok(new UserPublicProfileDto
        {
            UserId = user.Id,
            FullName = user.FullName,
            AvatarUrl = user.AvatarUrl,
            Bio = user.Bio,
            Level = user.Level,
            TotalXp = user.TotalXp,
            CreatedCourses = hobbies.Where(hobby => hobby.IsCourse && !hobby.IsWorkshop).ToList(),
            Workshops = hobbies.Where(hobby => hobby.IsWorkshop).ToList(),
            Posts = posts
        });
    }

    private static string? EmptyToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}