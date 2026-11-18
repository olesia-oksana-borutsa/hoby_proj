namespace HobbyPlatform.Shared.Dtos.Media;

public class UserMediaDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public Guid? HobbyId { get; set; }
    public string Url { get; set; } = string.Empty;
    public string MediaType { get; set; } = "Image";
    public string? Caption { get; set; }
    public DateTime CreatedAt { get; set; }
}