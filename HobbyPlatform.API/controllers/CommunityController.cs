using HobbyPlatform.API.Data;
using HobbyPlatform.Shared.Dtos.Community;
using HobbyPlatform.Shared.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace HobbyPlatform.API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class CommunityController : ControllerBase
{
    private readonly AppDbContext _context;

    public CommunityController(AppDbContext context)
    {
        _context = context;
    }

    [HttpGet]
    public async Task<IActionResult> GetFeed([FromQuery] Guid userId)
    {
        var projects = await _context.UserProjects
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
        var userIds = projects.Select(p => p.UserId).Distinct().ToList();
        var users = await _context.Users.Where(u => userIds.Contains(u.Id)).ToListAsync();

        var result = new List<CommunityPostDto>();
        foreach (var project in projects)
        {
            var author = users.FirstOrDefault(u => u.Id == project.UserId);
            var comments = await _context.ProjectComments
                .Where(c => c.ProjectId == project.Id)
                .OrderBy(c => c.CreatedAt)
                .ToListAsync();
            var likeCount = await _context.ProjectLikes.CountAsync(l => l.ProjectId == project.Id);
            var isLiked = userId != Guid.Empty &&
                await _context.ProjectLikes.AnyAsync(l => l.ProjectId == project.Id && l.UserId == userId);

            result.Add(new CommunityPostDto
            {
                Id = project.Id,
                UserId = project.UserId,
                HobbyId = project.HobbyId,
                Title = project.Title,
                Description = project.Description,
                MediaUrl = project.MediaUrl,
                MediaType = project.MediaType,
                CreatedAt = project.CreatedAt,
                AuthorName = author?.FullName ?? "Користувач",
                AuthorAvatarUrl = author?.AvatarUrl,
                LikeCount = likeCount,
                IsLiked = isLiked,
                Comments = comments
            });
        }
        return Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> CreateProject(CreateProjectDto dto)
    {
        if (dto.UserId == Guid.Empty)
            return BadRequest(new { message = "UserId є обов'язковим" });
        if (!await _context.Users.AnyAsync(u => u.Id == dto.UserId))
            return BadRequest(new { message = "Користувача не знайдено" });
        if (string.IsNullOrWhiteSpace(dto.Title))
            return BadRequest(new { message = "Назва роботи є обов'язковою" });
        if (string.IsNullOrWhiteSpace(dto.MediaUrl))
            return BadRequest(new { message = "Додайте фото або відео роботи" });

        var project = new UserProjectEntity
        {
            UserId = dto.UserId,
            HobbyId = dto.HobbyId,
            Title = dto.Title.Trim(),
            Description = dto.Description?.Trim() ?? string.Empty,
            MediaUrl = dto.MediaUrl,
            MediaType = dto.MediaType == "Video" ? "Video" : "Image"
        };
        _context.UserProjects.Add(project);
        await _context.SaveChangesAsync();
        return Ok(project);
    }

    [HttpPost("{id:guid}/like")]
    public async Task<IActionResult> ToggleLike(Guid id, [FromQuery] Guid userId)
    {
        if (!await _context.UserProjects.AnyAsync(p => p.Id == id))
            return NotFound(new { message = "Допис не знайдено" });
        var like = await _context.ProjectLikes
            .FirstOrDefaultAsync(l => l.ProjectId == id && l.UserId == userId);
        if (like != null)
        {
            _context.ProjectLikes.Remove(like);
            await _context.SaveChangesAsync();
        }
        else
        {
            _context.ProjectLikes.Add(new ProjectLikeEntity { ProjectId = id, UserId = userId });
            await _context.SaveChangesAsync();
        }
        var count = await _context.ProjectLikes.CountAsync(l => l.ProjectId == id);
        var isLiked = like == null;
        return Ok(new { likeCount = count, isLiked });
    }

    [HttpPost("{id:guid}/comments")]
    public async Task<IActionResult> AddComment(Guid id, CreateProjectCommentDto dto)
    {
        if (!await _context.UserProjects.AnyAsync(p => p.Id == id))
            return NotFound(new { message = "Допис не знайдено" });
        var user = await _context.Users.FindAsync(dto.UserId);
        if (user == null)
            return BadRequest(new { message = "Користувача не знайдено" });
        if (string.IsNullOrWhiteSpace(dto.Text))
            return BadRequest(new { message = "Текст коментаря є обов'язковим" });

        var comment = new ProjectCommentEntity
        {
            ProjectId = id,
            UserId = dto.UserId,
            AuthorName = string.IsNullOrWhiteSpace(dto.AuthorName) ? user.FullName : dto.AuthorName.Trim(),
            Text = dto.Text.Trim()
        };
        _context.ProjectComments.Add(comment);
        await _context.SaveChangesAsync();
        return Ok(comment);
    }
}
