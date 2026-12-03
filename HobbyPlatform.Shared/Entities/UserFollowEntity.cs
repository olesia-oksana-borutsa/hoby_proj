namespace HobbyPlatform.Shared.Entities;

public class UserFollowEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid FollowerId { get; set; }
    public Guid FollowedUserId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
