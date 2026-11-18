using System.Text.Json.Serialization;

namespace HobbyPlatform.Shared.Entities;

public class TaskEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HobbyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
    public int XpReward { get; set; } = 50;
    public string? DetailedInstructions { get; set; }
    public string? MediaUrl { get; set; }
    public string? MediaType { get; set; }

    [JsonIgnore]
    public HobbyEntity? Hobby { get; set; }

    [JsonIgnore]
    public ICollection<UserProgressEntity> UserProgresses { get; set; } = new List<UserProgressEntity>();
}