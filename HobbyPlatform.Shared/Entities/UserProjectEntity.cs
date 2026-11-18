namespace HobbyPlatform.Shared.Entities;

public class UserProjectEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid? HobbyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string MediaUrl { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Image";
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}
