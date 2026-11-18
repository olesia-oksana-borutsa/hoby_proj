namespace HobbyPlatform.Shared.Entities;

public class ProjectLikeEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid ProjectId { get; set; }
    public Guid UserId { get; set; }
}
