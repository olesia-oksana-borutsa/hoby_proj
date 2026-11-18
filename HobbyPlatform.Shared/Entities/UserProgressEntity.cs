using System.Text.Json.Serialization;

namespace HobbyPlatform.Shared.Entities;

public class UserProgressEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid UserId { get; set; }
    public Guid TaskId { get; set; }
    public bool IsCompleted { get; set; } = false;
    public DateTime? CompletedAt { get; set; }

    [JsonIgnore]
    public UserEntity? User { get; set; }

    [JsonIgnore]
    public TaskEntity? Task { get; set; }
}