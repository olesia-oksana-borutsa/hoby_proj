namespace HobbyPlatform.Shared.Entities;

public class UserMediaEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid? HobbyId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string? PublicId { get; set; } // Потрібно для видалення з Cloudinary
    public string MediaType { get; set; } = "Image"; // "Image" або "Video"
    public string? Caption { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
}