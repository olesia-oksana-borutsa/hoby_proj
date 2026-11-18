namespace HobbyPlatform.Shared.Entities;

public class UserFavoriteHobbyEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid HobbyId { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
