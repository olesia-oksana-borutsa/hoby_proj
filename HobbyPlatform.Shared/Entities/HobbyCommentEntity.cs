namespace HobbyPlatform.Shared.Entities;
using System.ComponentModel.DataAnnotations.Schema;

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
    public Guid? ParentCommentId { get; set; }
    [NotMapped]
    public string? AvatarUrl { get; set; }
    [NotMapped]
    public ICollection<HobbyCommentEntity> Replies { get; set; } = new List<HobbyCommentEntity>();
    [NotMapped]
    public bool CanEdit { get; set; }
    [NotMapped]
    public bool CanReply { get; set; }
    [NotMapped]
    public bool IsAuthorReply { get; set; }
}
