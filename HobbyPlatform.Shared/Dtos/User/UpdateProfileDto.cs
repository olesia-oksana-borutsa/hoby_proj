namespace HobbyPlatform.Shared.Dtos.User;

public class UpdateProfileDto
{
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Occupation { get; set; }
    public string? Experience { get; set; }
    public string? Bio { get; set; }
    public string? AvatarUrl { get; set; }
}
