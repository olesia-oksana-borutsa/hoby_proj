namespace HobbyPlatform.Shared.Entities;

public class HobbyRatingEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HobbyId { get; set; }
    public Guid UserId { get; set; }
    public int Rating { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }
}
