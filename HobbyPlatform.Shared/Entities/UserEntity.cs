using System.Text.Json.Serialization;

namespace HobbyPlatform.Shared.Entities;

public class UserEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Email { get; set; } = string.Empty;

    [JsonIgnore]
    public string PasswordHash { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Occupation { get; set; }
    public string? Experience { get; set; }
    public string? Bio { get; set; }
    public string? AvatarUrl { get; set; }
    public int TotalXp { get; set; } = 0;
    public int Level { get; set; } = 1;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    [JsonIgnore]
    public string? SessionTokenHash { get; set; }
    [JsonIgnore]
    public DateTime? SessionExpiresAt { get; set; }

    public UserOnboardingEntity? Onboarding { get; set; }
    public ICollection<UserProgressEntity> Progresses { get; set; } = new List<UserProgressEntity>();
}