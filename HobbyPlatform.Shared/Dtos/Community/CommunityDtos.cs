using HobbyPlatform.Shared.Entities;

namespace HobbyPlatform.Shared.Dtos.Community;

public class CreateProjectDto
{
    public Guid UserId { get; set; }
    public Guid? HobbyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string MediaUrl { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Image";
}

public class CreateProjectCommentDto
{
    public Guid UserId { get; set; }
    public string? AuthorName { get; set; }
    public string Text { get; set; } = string.Empty;
}

public class CommunityPostDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? HobbyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string MediaUrl { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Image";
    public DateTime CreatedAt { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string? AuthorAvatarUrl { get; set; }
    public int LikeCount { get; set; }
    public bool IsLiked { get; set; }
    public bool IsOwnPost { get; set; }
    public List<CommunityCommentDto> Comments { get; set; } = [];
}

public class CommunityLikeStatusDto
{
    public int LikeCount { get; set; }
    public bool IsLiked { get; set; }
}

public class CommunityCommentDto
{
    public Guid Id { get; set; }
    public Guid ProjectId { get; set; }
    public Guid UserId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string? AuthorAvatarUrl { get; set; }
    public string Text { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}

public class UpdateProjectDto
{
    public Guid UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string MediaUrl { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Image";
}
