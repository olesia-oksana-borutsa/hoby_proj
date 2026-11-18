namespace HobbyPlatform.Shared.Entities;

public class HobbyCommentEntity
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid HobbyId { get; set; }
    public Guid UserId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public string Text { get; set; } = string.Empty;
    public bool IsQuestionToAuthor { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public string? MediaUrl { get; set; }
    public string? MediaType { get; set; }
    public bool IsFinalReport { get; set; }
}
