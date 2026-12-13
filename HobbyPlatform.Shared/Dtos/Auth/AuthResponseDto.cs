namespace HobbyPlatform.Shared.Dtos.Auth;

public class AuthResponseDto
{
    public Guid UserId { get; set; }
    public string Email { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public bool HasCompletedOnboarding { get; set; }
    public string? AccessToken { get; set; }
    public DateTime? ExpiresAt { get; set; }
}
