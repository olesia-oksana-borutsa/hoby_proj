namespace HobbyPlatform.Shared.Entities;

public class UserHobbySubscriptionEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid HobbyId { get; set; }
    public DateTime SubscribedAt { get; set; } = DateTime.UtcNow;
}
