using HobbyPlatform.Shared.Entities;

namespace HobbyPlatform.Shared.Dtos.Hobbies;

public class HobbyTaskDto
{
    public Guid? Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string? DetailedInstructions { get; set; }
    public string? MediaUrl { get; set; }
    public string? MediaType { get; set; }
    public int OrderIndex { get; set; }
    public int XpReward { get; set; } = 50;
}

public class CreateOrUpdateHobbyDto
{
    public Guid AuthorId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public string Category { get; set; } = string.Empty;
    public string Difficulty { get; set; } = "Beginner";
    public decimal EstimatedMonthlyCost { get; set; }
    public string Format { get; set; } = "Both";
    public string ActivityType { get; set; } = "Calm";
    public string? CoverImageUrl { get; set; }
    public bool IsCourse { get; set; } = true;
    public bool IsWorkshop { get; set; }
    public DateTime? StartDate { get; set; }
    public int DiscountPercent { get; set; }
    public bool IsOffline { get; set; }
    public string? LocationAddress { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public List<HobbyTaskDto> Tasks { get; set; } = [];
}

public class HobbyCommentDto
{
    public Guid UserId { get; set; }
    public string? AuthorName { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsQuestionToAuthor { get; set; }
    public string? MediaUrl { get; set; }
    public string? MediaType { get; set; }
    public bool IsFinalReport { get; set; }
    public Guid? ParentCommentId { get; set; }
}

public class ReplyCommentDto
{
    public Guid UserId { get; set; }
    public string? AuthorName { get; set; }
    public string Text { get; set; } = string.Empty;
}

public class SubscribedHobbyDto
{
    public HobbyEntity Hobby { get; set; } = new();
    public string? AuthorName { get; set; }
    public int CompletedTaskCount { get; set; }
    public int TotalTaskCount { get; set; }
    public int ProgressPercent { get; set; }
}

public class UpdateCommentDto
{
    public Guid UserId { get; set; }
    public string Text { get; set; } = string.Empty;
    public bool IsQuestionToAuthor { get; set; }
    public string? MediaUrl { get; set; }
    public string? MediaType { get; set; }
}

public class HobbyRatingDto
{
    public Guid UserId { get; set; }
    public int Rating { get; set; }
}

public class HobbyDetailsDto
{
    public HobbyEntity Hobby { get; set; } = new();
    public bool IsOffline { get; set; }
    public string? LocationAddress { get; set; }
    public double? Latitude { get; set; }
    public double? Longitude { get; set; }
    public string? AuthorName { get; set; }
    public double AverageRating { get; set; }
    public bool IsSubscribed { get; set; }
    public bool CanViewFullSteps { get; set; }
    public bool IsFavorite { get; set; }
    public int CompletedTaskCount { get; set; }
    public int TotalTaskCount { get; set; }
    public bool IsCompleted { get; set; }
}

public class HobbyLocationDto
{
    public Guid Id { get; set; }
    public Guid HobbyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? ScheduleInfo { get; set; }
    public bool IsPrimaryAuthorLocation { get; set; }
}

public class CraftPlaceDto
{
    public Guid Id { get; set; }
    public Guid? HobbyId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string Address { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public double Latitude { get; set; }
    public double Longitude { get; set; }
    public string? ScheduleInfo { get; set; }
}
