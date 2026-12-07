namespace HobbyPlatform.Shared.Entities;

using System.ComponentModel.DataAnnotations.Schema;

public class HobbyEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "Beginner";
    public decimal EstimatedMonthlyCost { get; set; }
    public string Format { get; set; } = "Both";
    public string ActivityType { get; set; } = "Calm";
    public string? ImageUrl { get; set; }
    public Guid AuthorId { get; set; }
    public string? CoverImageUrl { get; set; }
    public bool IsCourse { get; set; }
    public bool IsWorkshop { get; set; }
    public DateTime? StartDate { get; set; }
    public int DiscountPercent { get; set; }
    public bool IsOffline { get; set; }
    public string? LocationAddress { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }

    [NotMapped]
    public bool IsFavorite { get; set; }

    [NotMapped]
    public bool IsSubscribed { get; set; }

    [NotMapped]
    public int ProgressPercent { get; set; }

    [NotMapped]
    public int TotalXp => Tasks?.Sum(task => task.XpReward) ?? 0;

    public ICollection<TaskEntity> Tasks { get; set; } = new List<TaskEntity>();
}