using HobbyPlatform.Shared.Dtos.Community;
using HobbyPlatform.Shared.Entities;

namespace HobbyPlatform.Shared.Dtos.User;

public class UserPublicProfileDto
{
    public Guid UserId { get; set; }
    public string FullName { get; set; } = string.Empty;
    public string? AvatarUrl { get; set; }
    public string? Bio { get; set; }
    public string? Occupation { get; set; }
    public int Level { get; set; }
    public int TotalXp { get; set; }
    public int FollowersCount { get; set; }
    public bool IsFollowedByCurrentUser { get; set; }
    public List<HobbyEntity> CreatedCourses { get; set; } = [];
    public List<HobbyEntity> Workshops { get; set; } = [];
    public List<CommunityPostDto> Posts { get; set; } = [];
}
