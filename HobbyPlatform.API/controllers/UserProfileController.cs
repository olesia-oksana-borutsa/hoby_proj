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
    public async Task<ActionResult<UserPublicProfileDto>> GetPublicProfile(
        Guid userId,
        [FromQuery] Guid currentUserId = default)
    {
        var user = await _context.Users
            .AsNoTracking()
            .FirstOrDefaultAsync(profile => profile.Id == userId);
        if (user == null)
            return NotFound(new { message = "Профіль не знайдено" });

        var hobbies = await _context.Hobbies
            .AsNoTracking()
            .Include(hobby => hobby.Tasks)
            .Where(hobby => hobby.AuthorId == userId)
            .OrderByDescending(hobby => hobby.Id)
            .ToListAsync();
        var projects = await _context.UserProjects
            .AsNoTracking()
            .Where(project => project.UserId == userId)
            .OrderByDescending(project => project.CreatedAt)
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
            likes = await _context.ProjectLikes
                .AsNoTracking()
                .Where(like => projectIds.Contains(like.ProjectId))
                .ToListAsync();
        }
        var commenterIds = comments.Select(comment => comment.UserId).Distinct().ToList();
        var commentAuthors = commenterIds.Count == 0
            ? new Dictionary<Guid, UserEntity>()
            : await _context.Users
                .AsNoTracking()
                .Where(author => commenterIds.Contains(author.Id))
                .ToDictionaryAsync(author => author.Id);

        var followersCount = await _context.UserFollows
            .AsNoTracking()
            .CountAsync(follow => follow.FollowedUserId == userId);
        var isFollowedByCurrentUser = currentUserId != Guid.Empty &&
            currentUserId != userId &&
            await _context.UserFollows.AsNoTracking()
                .AnyAsync(follow =>
                    follow.FollowerId == currentUserId &&
                    follow.FollowedUserId == userId);

        var posts = projects.Select(project => new CommunityPostDto
        {
            Id = project.Id,
            UserId = project.UserId,
            HobbyId = project.HobbyId,
            Title = project.Title,
            Description = project.Description,
            MediaUrl = GetHttpMediaUrl(project.MediaUrl),
            MediaType = project.MediaType,
            CreatedAt = project.CreatedAt,
            AuthorName = user.FullName,
            AuthorAvatarUrl = user.AvatarUrl,
            LikeCount = likes.Count(like => like.ProjectId == project.Id),
            IsLiked = currentUserId != Guid.Empty &&
                likes.Any(like => like.ProjectId == project.Id && like.UserId == currentUserId),
            IsOwnPost = currentUserId != Guid.Empty && project.UserId == currentUserId,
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

        foreach (var hobby in hobbies)
        {
            if (!hobby.IsCourse && !hobby.IsWorkshop && hobby.StartDate.HasValue)
            {
                hobby.IsWorkshop = true;
            }
        }

        return Ok(new UserPublicProfileDto
        {
            UserId = user.Id,
            FullName = user.FullName,
            AvatarUrl = user.AvatarUrl,
            Bio = user.Bio,
            Occupation = user.Occupation,
            Level = user.Level,
            TotalXp = user.TotalXp,
            FollowersCount = followersCount,
            IsFollowedByCurrentUser = isFollowedByCurrentUser,
            CreatedCourses = hobbies.Where(hobby => hobby.IsCourse).ToList(),
            Workshops = hobbies.Where(hobby => hobby.IsWorkshop).ToList(),
            Posts = posts
        });
    }

    [HttpPost("{userId:guid}/follow")]
    public async Task<ActionResult<UserFollowStatusDto>> FollowUser(
        Guid userId,
        [FromQuery] Guid currentUserId)
    {
        if (currentUserId == Guid.Empty || currentUserId == userId)
            return BadRequest(new { message = "Не вдалося створити підписку на автора" });
        if (!await _context.Users.AsNoTracking().AnyAsync(user => user.Id == userId) ||
            !await _context.Users.AsNoTracking().AnyAsync(user => user.Id == currentUserId))
            return NotFound(new { message = "Користувача не знайдено" });

        var existing = await _context.UserFollows.FirstOrDefaultAsync(follow =>
            follow.FollowerId == currentUserId && follow.FollowedUserId == userId);
        if (existing is null)
        {
            _context.UserFollows.Add(new UserFollowEntity
            {
                FollowerId = currentUserId,
                FollowedUserId = userId
            });
            await _context.SaveChangesAsync();
        }

        return Ok(await GetFollowStatusAsync(userId, currentUserId));
    }

    [HttpDelete("{userId:guid}/follow")]
    public async Task<ActionResult<UserFollowStatusDto>> UnfollowUser(
        Guid userId,
        [FromQuery] Guid currentUserId)
    {
        var follow = await _context.UserFollows.FirstOrDefaultAsync(item =>
            item.FollowerId == currentUserId && item.FollowedUserId == userId);
        if (follow is not null)
        {
            _context.UserFollows.Remove(follow);
            await _context.SaveChangesAsync();
        }

        return Ok(await GetFollowStatusAsync(userId, currentUserId));
    }

    [HttpGet("{userId:guid}/messages")]
    public async Task<ActionResult<List<DirectMessageDto>>> GetDirectMessages(
        Guid userId,
        [FromQuery] Guid currentUserId)
    {
        if (currentUserId == Guid.Empty || currentUserId == userId)
            return BadRequest(new { message = "Некоректний учасник діалогу" });

        var userNames = await _context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId || user.Id == currentUserId)
            .ToDictionaryAsync(user => user.Id, user => user.FullName);
        if (userNames.Count != 2)
            return NotFound(new { message = "Користувача не знайдено" });

        var messages = await _context.DirectMessages
            .AsNoTracking()
            .Where(message =>
                (message.SenderId == currentUserId && message.ReceiverId == userId) ||
                (message.SenderId == userId && message.ReceiverId == currentUserId))
            .OrderByDescending(message => message.CreatedAt)
            .Take(100)
            .ToListAsync();

        return Ok(messages
            .OrderBy(message => message.CreatedAt)
            .Select(message => ToDirectMessageDto(message, currentUserId, userNames[message.SenderId]))
            .ToList());
    }

    [HttpPost("{userId:guid}/messages")]
    public async Task<ActionResult<DirectMessageDto>> SendDirectMessage(
        Guid userId,
        [FromQuery] Guid currentUserId,
        [FromBody] SendDirectMessageDto dto)
    {
        var text = dto.Text?.Trim() ?? string.Empty;
        if (currentUserId == Guid.Empty || dto.SenderId != currentUserId ||
            currentUserId == userId)
            return BadRequest(new { message = "Некоректний відправник повідомлення" });
        if (string.IsNullOrWhiteSpace(text) || text.Length > 4000)
            return BadRequest(new { message = "Повідомлення має містити від 1 до 4000 символів" });

        var users = await _context.Users
            .AsNoTracking()
            .Where(user => user.Id == userId || user.Id == currentUserId)
            .ToDictionaryAsync(user => user.Id, user => user.FullName);
        if (users.Count != 2)
            return NotFound(new { message = "Користувача не знайдено" });

        var message = new DirectMessageEntity
        {
            SenderId = currentUserId,
            ReceiverId = userId,
            Text = text
        };
        _context.DirectMessages.Add(message);
        await _context.SaveChangesAsync();

        return Ok(ToDirectMessageDto(message, currentUserId, users[currentUserId]));
    }

    private async Task<UserFollowStatusDto> GetFollowStatusAsync(Guid userId, Guid currentUserId) =>
        new()
        {
            FollowersCount = await _context.UserFollows
                .AsNoTracking()
                .CountAsync(follow => follow.FollowedUserId == userId),
            IsFollowedByCurrentUser = currentUserId != Guid.Empty &&
                currentUserId != userId &&
                await _context.UserFollows.AsNoTracking()
                    .AnyAsync(follow =>
                        follow.FollowerId == currentUserId &&
                        follow.FollowedUserId == userId)
        };

    private static DirectMessageDto ToDirectMessageDto(
        DirectMessageEntity message,
        Guid currentUserId,
        string senderName) =>
        new()
        {
            Id = message.Id,
            SenderId = message.SenderId,
            ReceiverId = message.ReceiverId,
            SenderName = senderName,
            Text = message.Text,
            CreatedAt = message.CreatedAt,
            IsSentByCurrentUser = message.SenderId == currentUserId
        };

    private static string GetHttpMediaUrl(string? mediaUrl) =>
        Uri.TryCreate(mediaUrl, UriKind.Absolute, out var uri) &&
        (string.Equals(uri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) ||
         string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.OrdinalIgnoreCase))
            ? uri.ToString()
            : string.Empty;

    private static string? EmptyToNull(string? value)
    {
        var trimmed = value?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }
}