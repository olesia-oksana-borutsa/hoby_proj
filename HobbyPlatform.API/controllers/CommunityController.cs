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
            .AsNoTracking()
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
        var projectIds = projects.Select(project => project.Id).ToList();
        List<ProjectCommentEntity> comments = [];
        List<ProjectLikeEntity> likes = [];
        if (projectIds.Count > 0)
        {
            comments = await _context.ProjectComments
                .AsNoTracking()
                .Where(comment => projectIds.Contains(comment.ProjectId))
                .OrderBy(comment => comment.CreatedAt)
                .ToListAsync();
            likes = await _context.ProjectLikes.AsNoTracking()
                .Where(like => projectIds.Contains(like.ProjectId))
                .ToListAsync();
        }
        var userIds = projects.Select(project => project.UserId)
            .Concat(comments.Select(comment => comment.UserId))
            .Distinct()
            .ToList();
        var users = await _context.Users
            .AsNoTracking()
            .Where(user => userIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id);

        var result = new List<CommunityPostDto>();
        foreach (var project in projects)
        {
            var mediaUrl = GetHttpMediaUrl(project.MediaUrl) ?? string.Empty;
            var mediaType = NormalizeMediaType(project.MediaType, mediaUrl);
            if (mediaType != "Video" && mediaType != "Image")
                mediaType = "Image";
            users.TryGetValue(project.UserId, out var author);
            var projectLikes = likes.Where(like => like.ProjectId == project.Id).ToList();

            result.Add(new CommunityPostDto
            {
                Id = project.Id,
                UserId = project.UserId,
                HobbyId = project.HobbyId,
                Title = project.Title,
                Description = project.Description,
                MediaUrl = mediaUrl,
                MediaType = mediaType,
                CreatedAt = project.CreatedAt,
                AuthorName = author?.FullName ?? "Користувач",
                AuthorAvatarUrl = author?.AvatarUrl,
                LikeCount = projectLikes.Count,
                IsLiked = userId != Guid.Empty && projectLikes.Any(like => like.UserId == userId),
                IsOwnPost = userId != Guid.Empty && project.UserId == userId,
                Comments = comments
                    .Where(comment => comment.ProjectId == project.Id)
                    .Select(comment => ToCommentDto(comment, users))
                    .ToList()
            });
        }
        return Ok(result);
    }

    [HttpPost]
    public async Task<IActionResult> CreateProject(CreateProjectDto dto)
    {
        if (dto.UserId == Guid.Empty)
            return BadRequest(new { message = "UserId є обов'язковим" });
        var author = await _context.Users.AsNoTracking()
            .FirstOrDefaultAsync(user => user.Id == dto.UserId);
        if (author is null)
            return BadRequest(new { message = "Користувача не знайдено" });
        if (string.IsNullOrWhiteSpace(dto.Title))
            return BadRequest(new { message = "Назва роботи є обов'язковою" });
        var mediaUrl = GetHttpMediaUrl(dto.MediaUrl);
        if (mediaUrl is null)
            return BadRequest(new { message = "Завантажте фото або відео через медіасервіс" });

        var project = new UserProjectEntity
        {
            UserId = dto.UserId,
            HobbyId = dto.HobbyId,
            Title = dto.Title.Trim(),
            Description = dto.Description?.Trim() ?? string.Empty,
            MediaUrl = mediaUrl,
            MediaType = NormalizeMediaType(dto.MediaType, mediaUrl)
        };
        _context.UserProjects.Add(project);
        await _context.SaveChangesAsync();
        return Ok(new CommunityPostDto
        {
            Id = project.Id,
            UserId = project.UserId,
            HobbyId = project.HobbyId,
            Title = project.Title,
            Description = project.Description,
            MediaUrl = project.MediaUrl,
            MediaType = project.MediaType,
            CreatedAt = project.CreatedAt,
            AuthorName = author.FullName,
            AuthorAvatarUrl = author.AvatarUrl,
            IsOwnPost = true
        });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> UpdateProject(Guid id, UpdateProjectDto dto)
    {
        var project = await _context.UserProjects.FindAsync(id);
        if (project == null)
            return NotFound(new { message = "Допис не знайдено" });
        if (project.UserId != dto.UserId)
            return StatusCode(StatusCodes.Status403Forbidden, new { message = "Редагувати можна лише власний допис" });
        if (string.IsNullOrWhiteSpace(dto.Title))
            return BadRequest(new { message = "Назва роботи є обов'язковою" });
        var mediaUrl = GetHttpMediaUrl(dto.MediaUrl);
        if (mediaUrl is null)
            return BadRequest(new { message = "Медіафайл має бути завантажений через медіасервіс" });

        project.Title = dto.Title.Trim();
        project.Description = dto.Description?.Trim() ?? string.Empty;
        project.MediaUrl = mediaUrl;
        project.MediaType = NormalizeMediaType(dto.MediaType, project.MediaUrl);
        await _context.SaveChangesAsync();
        return Ok(project);
    }

    [HttpGet("user/{userId:guid}")]
    public async Task<IActionResult> GetUserPosts(
        Guid userId,
        [FromQuery] Guid currentUserId = default)
    {
        var projects = await _context.UserProjects
            .AsNoTracking()
            .Where(p => p.UserId == userId)
            .OrderByDescending(p => p.CreatedAt)
            .ToListAsync();
        var projectIds = projects.Select(project => project.Id).ToList();

        List<ProjectCommentEntity> comments = [];
        List<ProjectLikeEntity> likes = [];
        if (projectIds.Count > 0)
        {
            comments = await _context.ProjectComments.AsNoTracking()
                .Where(c => projectIds.Contains(c.ProjectId))
                .ToListAsync();
            likes = await _context.ProjectLikes.AsNoTracking()
                .Where(l => projectIds.Contains(l.ProjectId))
                .ToListAsync();
        }
        var commentUserIds = comments.Select(comment => comment.UserId)
            .Append(userId)
            .Distinct()
            .ToList();
        var users = await _context.Users
            .AsNoTracking()
            .Where(user => commentUserIds.Contains(user.Id))
            .ToDictionaryAsync(user => user.Id);
        users.TryGetValue(userId, out var author);

        var result = projects.Select(project =>
        {
            var mediaUrl = GetHttpMediaUrl(project.MediaUrl) ?? string.Empty;
            var mediaType = NormalizeMediaType(project.MediaType, mediaUrl);
            return new CommunityPostDto
            {
                Id = project.Id,
                UserId = project.UserId,
                HobbyId = project.HobbyId,
                Title = project.Title,
                Description = project.Description,
                MediaUrl = mediaUrl,
                MediaType = mediaType,
                CreatedAt = project.CreatedAt,
                AuthorName = author?.FullName ?? "Користувач",
                AuthorAvatarUrl = author?.AvatarUrl,
                LikeCount = likes.Count(l => l.ProjectId == project.Id),
                IsLiked = currentUserId != Guid.Empty &&
                    likes.Any(like => like.ProjectId == project.Id && like.UserId == currentUserId),
                IsOwnPost = currentUserId != Guid.Empty && project.UserId == currentUserId,
                Comments = comments.Where(comment => comment.ProjectId == project.Id)
                    .Select(comment => ToCommentDto(comment, users))
                    .ToList()
            };
        }).ToList();
        return Ok(result);
    }

    [HttpPost("{id:guid}/like")]
    public async Task<IActionResult> ToggleLike(Guid id, [FromQuery] Guid userId)
    {
        if (!await _context.UserProjects.AnyAsync(p => p.Id == id))
            return NotFound(new { message = "Допис не знайдено" });
        if (userId == Guid.Empty || !await _context.Users.AnyAsync(user => user.Id == userId))
            return BadRequest(new { message = "Користувача не знайдено" });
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
        return Ok(new CommunityLikeStatusDto { LikeCount = count, IsLiked = isLiked });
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

    private static string NormalizeMediaType(string? mediaType, string? mediaUrl)
    {
        if (string.Equals(mediaType, "Video", StringComparison.OrdinalIgnoreCase))
            return "Video";
        if (string.Equals(mediaType, "Image", StringComparison.OrdinalIgnoreCase))
            return "Image";

        var path = mediaUrl?.Split('?', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "";
        var extension = Path.GetExtension(path).ToLowerInvariant();
        return extension is ".mp4" or ".mov" or ".webm" or ".avi" ? "Video" : "Image";
    }

    private static string? GetHttpMediaUrl(string? mediaUrl) =>
        Uri.TryCreate(mediaUrl, UriKind.Absolute, out var uri) &&
        (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
         string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            ? uri.ToString()
            : null;

    private static CommunityCommentDto ToCommentDto(
        ProjectCommentEntity comment,
        IReadOnlyDictionary<Guid, UserEntity> users)
    {
        users.TryGetValue(comment.UserId, out var author);
        return new CommunityCommentDto
        {
            Id = comment.Id,
            ProjectId = comment.ProjectId,
            UserId = comment.UserId,
            AuthorName = comment.AuthorName,
            AuthorAvatarUrl = author?.AvatarUrl,
            Text = comment.Text,
            CreatedAt = comment.CreatedAt
        };
    }
}
